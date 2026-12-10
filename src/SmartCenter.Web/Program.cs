using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Interfaces;
using SmartCenter.BLL.Services;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Seed;
using SmartCenter.Web.Authorization;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Options (Part 13.2)
builder.Services.Configure<AiOptions>(builder.Configuration.GetSection(AiOptions.SectionName));
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
builder.Services.Configure<UploadOptions>(builder.Configuration.GetSection(UploadOptions.SectionName));
builder.Services.Configure<PaymobOptions>(builder.Configuration.GetSection(PaymobOptions.SectionName));

// 2. Database (EF Core + SQL Server)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=(localdb)\\MSSQLLocalDB;Database=SmartCenterDb;Trusted_Connection=True;MultipleActiveResultSets=true";

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// 3. Identity + Lockout + Claims Factory (FR1, FR2, NFR2)
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 6;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, AppClaimsPrincipalFactory>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// 4. Authorization Policies for Assistant Permissions (BR-14)
builder.Services.AddScoped<IAuthorizationHandler, AssistantPermissionHandler>();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(PolicyNames.CanTakeAttendance, p => p.Requirements.Add(new AssistantPermissionRequirement(AssistantPermissions.CanTakeAttendance)));
    options.AddPolicy(PolicyNames.CanRecordPayments, p => p.Requirements.Add(new AssistantPermissionRequirement(AssistantPermissions.CanRecordPayments)));
    options.AddPolicy(PolicyNames.CanViewStudents, p => p.Requirements.Add(new AssistantPermissionRequirement(AssistantPermissions.CanViewStudents)));
    options.AddPolicy(PolicyNames.CanManageSchedule, p => p.Requirements.Add(new AssistantPermissionRequirement(AssistantPermissions.CanManageSchedule)));
    options.AddPolicy(PolicyNames.CanViewReports, p => p.Requirements.Add(new AssistantPermissionRequirement(AssistantPermissions.CanViewReports)));
});

// 5. Localization (Arabic default RTL + English LTR, D-12)
builder.Services.AddLocalization();
var supportedCultures = new[] { new CultureInfo("ar"), new CultureInfo("en") };
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("ar");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
    options.RequestCultureProviders = [new CookieRequestCultureProvider()];
});

// 6. Shared & Foundation BLL Services (Part 5.4)
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient("Paymob");
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IOwnershipService, OwnershipService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddHttpClient();
builder.Services.AddScoped<ILocalAiProvider, LocalAiProvider>();
builder.Services.AddScoped<IAdvancedAiProvider, GeminiAiProvider>();
builder.Services.AddScoped<IAiService, AiService>();
builder.Services.AddScoped<IAiInsightsService, AiInsightsService>();
builder.Services.AddScoped<IEmailSender, MailKitEmailSender>();

// 6f. Notifications, Parent Portal & Online Payment Services (T3.1)
builder.Services.AddScoped<MockPaymentGateway>();
builder.Services.AddScoped<PaymobPaymentGateway>();
builder.Services.AddScoped<IPaymentGateway, ConfigurablePaymentGateway>();
builder.Services.AddScoped<IAnnouncementService, AnnouncementService>();
builder.Services.AddScoped<IFeedbackService, FeedbackService>();
builder.Services.AddScoped<IParentPortalService, ParentPortalService>();
builder.Services.AddScoped<IOnlinePaymentService, OnlinePaymentService>();

// 6g. Dashboards, Reports, Public Website & Backup Services (T3.2)
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IPublicSiteService, PublicSiteService>();
builder.Services.AddScoped<IBackupService, BackupService>();

builder.Services.AddScoped<ICenterSettingsService, CenterSettingsService>();
builder.Services.AddScoped<IUserManagementService, UserManagementService>();
builder.Services.AddScoped<IRegistrationRequestService, RegistrationRequestService>();
builder.Services.AddScoped<IAuditLogQueryService, AuditLogQueryService>();
builder.Services.AddScoped<IProfileService, ProfileService>();

// 6b. People & Academic Structure Services (T2.2)
builder.Services.AddScoped<IConflictChecker, ConflictChecker>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<IParentService, ParentService>();
builder.Services.AddScoped<ITeacherService, TeacherService>();
builder.Services.AddScoped<IAssistantService, AssistantService>();
builder.Services.AddScoped<IAcademicTermService, AcademicTermService>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddScoped<IGroupService, GroupService>();
builder.Services.AddScoped<ISessionService, SessionService>();
builder.Services.AddScoped<ICalendarService, CalendarService>();

// 6c. Attendance, Content & Assignments Services (T2.3)
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddScoped<ILectureService, LectureService>();
builder.Services.AddScoped<IAssignmentService, AssignmentService>();

// 6d. Assessment Engine Services (T2.4)
builder.Services.AddScoped<IQuestionBankService, QuestionBankService>();
builder.Services.AddScoped<IQuizService, QuizService>();
builder.Services.AddScoped<IGradebookService, GradebookService>();

// 6e. Finance Core Services (T2.5)
builder.Services.AddScoped<IPdfService, PdfService>();
builder.Services.AddScoped<ISubscriptionPlanService, SubscriptionPlanService>();
builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IExpenseService, ExpenseService>();
builder.Services.AddScoped<ITeacherPayService, TeacherPayService>();

builder.Services.AddScoped<CenterBrandingActionFilter>();
builder.Services.AddControllersWithViews(options =>
    {
        options.Filters.AddService<CenterBrandingActionFilter>();
    })
    .AddViewLocalization()
    .AddDataAnnotationsLocalization();

var app = builder.Build();

// 7. Development Seeder (Part 10.4)
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    var db = services.GetRequiredService<ApplicationDbContext>();
    var isSqliteTestHost = string.Equals(
        db.Database.ProviderName,
        "Microsoft.EntityFrameworkCore.Sqlite",
        StringComparison.OrdinalIgnoreCase);

    if (!isSqliteTestHost && db.Database.GetMigrations().Any())
    {
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
        {
            await db.Database.MigrateAsync();
        }
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
    }

    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    await DbSeeder.SeedAsync(db, userManager, roleManager);
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");

app.UseRouting();
app.UseRequestLocalization();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program { }
