using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SmartCenter.DAL.Entities;

namespace SmartCenter.DAL.Data;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: ApplicationDbContext with all Part 7.1 + Part 7.2 entities,
//              CenterId=1 enforcement, UTC timestamps, Restrict FKs, and indexes.
// What is left: Generate SchemaV1 migration via `dotnet ef migrations add SchemaV1`
//              once NuGet packages restore cleanly.
// Depends on:  T1.4 database-schema.md
// Used by:     All BLL services (T2.1–T3.3)
// ═══════════════════════════════════════════════════════════════════════════
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Center> Centers => Set<Center>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Parent> Parents => Set<Parent>();
    public DbSet<ParentStudent> ParentStudents => Set<ParentStudent>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<Assistant> Assistants => Set<Assistant>();
    public DbSet<RegistrationRequest> RegistrationRequests => Set<RegistrationRequest>();

    public DbSet<AcademicTerm> AcademicTerms => Set<AcademicTerm>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<GroupSchedule> GroupSchedules => Set<GroupSchedule>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<WaitlistEntry> WaitlistEntries => Set<WaitlistEntry>();
    public DbSet<Attendance> Attendances => Set<Attendance>();

    public DbSet<Lecture> Lectures => Set<Lecture>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();
    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();
    public DbSet<Grade> Grades => Set<Grade>();

    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<Installment> Installments => Set<Installment>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<TeacherPayRule> TeacherPayRules => Set<TeacherPayRule>();

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<StudentFeedback> StudentFeedbacks => Set<StudentFeedback>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<StudentRiskSnapshot> StudentRiskSnapshots => Set<StudentRiskSnapshot>();
    public DbSet<AiRequestLog> AiRequestLogs => Set<AiRequestLog>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyConventions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyConventions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyConventions()
    {
        var now = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ICenterScoped>())
        {
            if (entry.State == EntityState.Added || entry.State == EntityState.Modified)
            {
                // Decision D-02: single-center platform keeps CenterId fixed to 1
                entry.Entity.CenterId = 1;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ApplicationUser>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CenterId = 1;
                entry.Entity.CreatedAt = now;
            }
        }

        if (string.Equals(Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal))
        {
            foreach (var entry in ChangeTracker.Entries()
                .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified))
            {
                var rvProp = entry.Metadata.FindProperty("RowVersion");
                if (rvProp != null && rvProp.ClrType == typeof(byte[]))
                {
                    var current = entry.Property("RowVersion").CurrentValue as byte[];
                    if (entry.State == EntityState.Added && (current == null || current.Length == 0))
                    {
                        entry.Property("RowVersion").CurrentValue = Guid.NewGuid().ToByteArray()[..8];
                    }
                    else if (entry.State == EntityState.Modified)
                    {
                        entry.Property("RowVersion").CurrentValue = Guid.NewGuid().ToByteArray()[..8];
                    }
                }
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Enforce DeleteBehavior.Restrict across all domain foreign keys (Part 7.4)
        foreach (var fk in builder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }

        // Enforce decimal(18,2) on all decimal properties (BR-08, Part 13.2)
        foreach (var prop in builder.Model.GetEntityTypes()
            .SelectMany(t => t.GetProperties())
            .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            prop.SetPrecision(18);
            prop.SetScale(2);
        }

        if (string.Equals(Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal))
        {
            // SQLite has no native rowversion column generator; ApplicationDbContext populates RowVersion in ApplyConventions().
            foreach (var prop in builder.Model.GetEntityTypes()
                .SelectMany(t => t.GetProperties())
                .Where(p => p.Name == "RowVersion" && p.ClrType == typeof(byte[])))
            {
                prop.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
            }
        }

        // ApplicationUser unique email (D-09)
        builder.Entity<ApplicationUser>(e =>
        {
            e.HasIndex(u => u.NormalizedEmail).IsUnique();
            e.Property(u => u.FullName).HasMaxLength(150);
        });

        builder.Entity<Center>(e =>
        {
            e.Property(c => c.Name).HasMaxLength(200);
            e.Property(c => c.CurrencyLabel).HasMaxLength(20).HasDefaultValue("EGP");
            e.Property(c => c.PrimaryColor).HasMaxLength(20);
            e.Property(c => c.SecondaryColor).HasMaxLength(20);
            e.Property(c => c.LogoPath).HasMaxLength(500);
        });

        builder.Entity<Student>(e =>
        {
            e.HasOne(s => s.User).WithOne(u => u.StudentProfile).HasForeignKey<Student>(s => s.UserId);
            e.HasIndex(s => s.UserId).IsUnique();
            e.HasIndex(s => s.QrToken).IsUnique();
            e.HasIndex(s => s.StudentCode).IsUnique();
            e.Property(s => s.FullName).HasMaxLength(150);
            e.Property(s => s.StudentCode).HasMaxLength(50);
            e.Property(s => s.QrToken).HasMaxLength(64);
        });

        builder.Entity<Parent>(e =>
        {
            e.HasOne(p => p.User).WithOne(u => u.ParentProfile).HasForeignKey<Parent>(p => p.UserId);
            e.HasIndex(p => p.UserId).IsUnique();
            e.HasIndex(p => p.Email).IsUnique();
            e.Property(p => p.FullName).HasMaxLength(150);
            e.Property(p => p.Email).HasMaxLength(256);
            e.Property(p => p.Phone).HasMaxLength(30);
        });

        builder.Entity<ParentStudent>(e =>
        {
            e.HasIndex(ps => new { ps.ParentId, ps.StudentId }).IsUnique();
            e.Property(ps => ps.Relationship).HasMaxLength(50);
        });

        builder.Entity<Teacher>(e =>
        {
            e.HasOne(t => t.User).WithOne(u => u.TeacherProfile).HasForeignKey<Teacher>(t => t.UserId);
            e.HasIndex(t => t.UserId).IsUnique();
        });

        builder.Entity<Assistant>(e =>
        {
            e.HasOne(a => a.User).WithOne(u => u.AssistantProfile).HasForeignKey<Assistant>(a => a.UserId);
            e.HasIndex(a => a.UserId).IsUnique();
        });

        builder.Entity<RegistrationRequest>(e =>
        {
            e.HasOne(r => r.Reviewer).WithMany().HasForeignKey(r => r.ReviewedBy);
            e.HasIndex(r => r.Status);
            e.Property(r => r.Email).HasMaxLength(256);
        });

        builder.Entity<Session>(e =>
        {
            e.HasOne(s => s.OriginalSession).WithMany().HasForeignKey(s => s.OriginalSessionId);
            e.HasIndex(s => s.Status);
        });

        builder.Entity<Enrollment>().HasIndex(x => x.Status);
        builder.Entity<WaitlistEntry>().HasIndex(w => new { w.GroupId, w.Status, w.Position });

        builder.Entity<Attendance>(e =>
        {
            e.HasIndex(a => new { a.StudentId, a.SessionId }).IsUnique();
            e.HasIndex(a => a.Status);
        });

        builder.Entity<AssignmentSubmission>(e =>
        {
            e.HasOne(s => s.Grader).WithMany().HasForeignKey(s => s.GradedBy);
            e.HasIndex(s => new { s.AssignmentId, s.StudentId }).IsUnique();
            e.HasIndex(s => s.Status);
        });

        builder.Entity<Quiz>().HasIndex(q => q.Status);

        builder.Entity<QuizQuestion>(e =>
        {
            e.HasIndex(qq => new { qq.QuizId, qq.QuestionId }).IsUnique();
        });

        builder.Entity<QuizAttempt>(e =>
        {
            e.HasIndex(qa => new { qa.QuizId, qa.StudentId, qa.AttemptNumber }).IsUnique();
            e.HasIndex(qa => qa.Status);
        });

        builder.Entity<AttemptAnswer>(e =>
        {
            e.HasIndex(aa => new { aa.AttemptId, aa.QuestionId }).IsUnique();
        });

        builder.Entity<Subscription>().HasIndex(s => s.Status);
        builder.Entity<Installment>().HasIndex(i => i.Status);

        builder.Entity<Payment>(e =>
        {
            e.HasIndex(p => p.Status);
            e.HasIndex(p => p.ProviderTransactionId).IsUnique().HasFilter("[ProviderTransactionId] IS NOT NULL");
            e.HasIndex(p => p.ReceiptNumber).IsUnique().HasFilter("[ReceiptNumber] IS NOT NULL");
        });

        builder.Entity<Expense>(e =>
        {
            e.HasOne(x => x.Creator).WithMany().HasForeignKey(x => x.CreatedBy);
        });

        builder.Entity<Announcement>(e =>
        {
            e.HasOne(x => x.Creator).WithMany().HasForeignKey(x => x.CreatedBy);
        });

        builder.Entity<Notification>().HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt });
        builder.Entity<AuditLog>().HasIndex(a => new { a.EntityName, a.Timestamp });
        builder.Entity<StudentRiskSnapshot>().HasIndex(r => new { r.StudentId, r.ComputedAt });
    }
}
