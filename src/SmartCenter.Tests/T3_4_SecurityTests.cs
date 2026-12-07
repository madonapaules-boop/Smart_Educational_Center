using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartCenter.BLL.Common;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;
using SmartCenter.DAL.Seed;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace SmartCenter.Tests;

public class T3_4_SecurityTests
{
    [Fact]
    public async Task Rbac_UnauthenticatedAndCrossRoleEndpoints_AreProperlyRestricted()
    {
        using var factory = new SmartCenterWebAppFactory();

        // 1. Unauthenticated requests to protected controllers redirect to /Account/Login
        var anon = factory.CreateBrowserClient(allowAutoRedirect: false);
        foreach (var path in new[] { "/Dashboard", "/Users", "/Students", "/Parent/Children", "/Quizzes", "/Payments", "/Backup", "/AuditLogs" })
        {
            var resp = await anon.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
            Assert.Contains("/Account/Login", resp.Headers.Location?.ToString());
        }

        // 2. Role restrictions (following AccessDenied redirect checks HTTP 403!)
        var studentClient = await factory.CreateAuthenticatedClientAsync("student1@smartcenter.local");
        var studentAuto = CreateAutoFollowClient(factory, studentClient);
        foreach (var forbidden in new[] { "/Users", "/Settings", "/AuditLogs", "/Backup", "/Plans", "/Expenses", "/TeacherPayRules", "/Attendance/Take?sessionId=1", "/AiInsights", "/Payments/Record" })
        {
            var resp = await studentClient.GetAsync(forbidden);
            var finalStatus = await ResolveAccessDeniedStatusAsync(studentClient, resp);
            Assert.Equal(HttpStatusCode.Forbidden, finalStatus);
        }

        var parentClient = await factory.CreateAuthenticatedClientAsync("parent1@smartcenter.local");
        foreach (var forbidden in new[] { "/Users", "/Quizzes/Create", "/Payments/Record", "/Attendance/Take?sessionId=1", "/Reports/Financial" })
        {
            var resp = await parentClient.GetAsync(forbidden);
            var finalStatus = await ResolveAccessDeniedStatusAsync(parentClient, resp);
            Assert.Equal(HttpStatusCode.Forbidden, finalStatus);
        }

        var teacherClient = await factory.CreateAuthenticatedClientAsync("teacher1@smartcenter.local");
        foreach (var forbidden in new[] { "/Users", "/Settings", "/Backup", "/Plans", "/Expenses", "/TeacherPayRules", "/Reports/Financial" })
        {
            var resp = await teacherClient.GetAsync(forbidden);
            var finalStatus = await ResolveAccessDeniedStatusAsync(teacherClient, resp);
            Assert.Equal(HttpStatusCode.Forbidden, finalStatus);
        }

        // 3. Assistant configurable permissions (BR-14):
        // DbSeeder sets CanTakeAttendance=true, CanRecordPayments=true, CanViewStudents=true, CanManageSchedule=false, CanViewReports=false
        var assistantClient = await factory.CreateAuthenticatedClientAsync("assistant1@smartcenter.local");
        Assert.Equal(HttpStatusCode.OK, (await assistantClient.GetAsync("/Attendance")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await assistantClient.GetAsync("/Students")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await assistantClient.GetAsync("/Payments")).StatusCode);

        foreach (var disabledForAssistant in new[] { "/Reports", "/Reports/Attendance", "/Quizzes", "/Lectures", "/Assignments", "/Users", "/Backup" })
        {
            var resp = await assistantClient.GetAsync(disabledForAssistant);
            var finalStatus = await ResolveAccessDeniedStatusAsync(assistantClient, resp);
            Assert.Equal(HttpStatusCode.Forbidden, finalStatus);
        }
        _ = studentAuto;
    }

    [Fact]
    public async Task ParentIsolation_ParentSeesOnlyOwnLinkedChildren_AcrossAllEndpoints()
    {
        using var factory = new SmartCenterWebAppFactory();
        var parent1 = await factory.CreateAuthenticatedClientAsync("parent1@smartcenter.local");

        int s1Id, s3Id, parent2Id, subPoorId, payment1Id;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            s1Id = (await db.Students.FirstAsync(s => s.StudentCode == "SC-2026-001")).Id;
            s3Id = (await db.Students.FirstAsync(s => s.StudentCode == "SC-2026-003")).Id;
            parent2Id = (await db.Parents.FirstAsync(p => p.Email == "parent2@smartcenter.local")).Id;
            subPoorId = (await db.Subscriptions.FirstAsync(s => s.StudentId == s3Id)).Id;
            payment1Id = (await db.Payments.FirstAsync()).Id;
        }

        // Parent1 CAN access own child (student1)
        Assert.Equal(HttpStatusCode.OK, (await parent1.GetAsync($"/Parent/Progress?studentId={s1Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await parent1.GetAsync($"/Reports/StudentProgressPdf?studentId={s1Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await parent1.GetAsync($"/Students/Details/{s1Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await parent1.GetAsync($"/Parent/Receipt/{payment1Id}")).StatusCode);

        // Parent1 CANNOT access Parent2's child (student3), Parent2's profile, or student3's subscription/PDF/QR
        Assert.Equal(HttpStatusCode.Forbidden, (await parent1.GetAsync($"/Parent/Progress?studentId={s3Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent1.GetAsync($"/Reports/StudentProgressPdf?studentId={s3Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent1.GetAsync($"/Students/Details/{s3Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent1.GetAsync($"/Students/QrCard/{s3Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent1.GetAsync($"/Students/QrImage/{s3Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent1.GetAsync($"/Parents/Details/{parent2Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent1.GetAsync($"/Subscriptions/Details/{subPoorId}")).StatusCode);

        // Parent1 CANNOT initiate online payment for student3's subscription
        var duesToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(parent1, "/Parent/Dues");
        var idorPay = await parent1.PostAsync("/Parent/PayDue", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["subscriptionId"] = subPoorId.ToString(),
            ["amount"] = "100",
            ["__RequestVerificationToken"] = duesToken
        }));
        Assert.Equal(HttpStatusCode.Forbidden, idorPay.StatusCode);

        // Parent2 CANNOT download student1's payment receipt
        var parent2 = await factory.CreateAuthenticatedClientAsync("parent2@smartcenter.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await parent2.GetAsync($"/Parent/Receipt/{payment1Id}")).StatusCode);
    }

    [Fact]
    public async Task TeacherAndStudentGroupIsolation_BlocksCrossGroupAndSubmissionAccess()
    {
        using var factory = new SmartCenterWebAppFactory();

        int mathGroupId, physLectureId, student1SubmissionId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var mathGroup = await db.Groups.FirstAsync(g => g.Name.Contains("الرياضيات"));
            var physGroup = await db.Groups.FirstAsync(g => g.Name.Contains("الفيزياء"));
            mathGroupId = mathGroup.Id;

            var lec = new Lecture
            {
                GroupId = physGroup.Id,
                Title = "Physics Private Lecture",
                TextContent = "Wave optics notes"
            };
            db.Lectures.Add(lec);
            await db.SaveChangesAsync();
            physLectureId = lec.Id;

            student1SubmissionId = (await db.AssignmentSubmissions.FirstAsync()).Id;
        }

        // Teacher2 cannot edit Teacher1's Math group
        var teacher2 = await factory.CreateAuthenticatedClientAsync("teacher2@smartcenter.local");
        var editGroupResp = await teacher2.GetAsync($"/Groups/Edit/{mathGroupId}");
        Assert.Equal(HttpStatusCode.Forbidden, await ResolveAccessDeniedStatusAsync(teacher2, editGroupResp));

        // Student2 (not enrolled in gPhys) cannot view gPhys lecture or download student1's submission
        var student2 = await factory.CreateAuthenticatedClientAsync("student2@smartcenter.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await student2.GetAsync($"/Lectures/Details/{physLectureId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student2.GetAsync($"/Assignments/DownloadSubmission?submissionId={student1SubmissionId}")).StatusCode);
    }

    [Fact]
    public async Task DeactivatedUser_RejectedAtLogin_AndRepeatedFailuresTriggerLockout()
    {
        using var factory = new SmartCenterWebAppFactory();

        // Deactivate student4 via Admin
        var admin = await factory.CreateAuthenticatedClientAsync("admin@smartcenter.local");
        string student4UserId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            student4UserId = (await db.Users.FirstAsync(u => u.Email == "student4@smartcenter.local")).Id;
        }

        var usersToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(admin, "/Users");
        var deactivateResp = await admin.PostAsync("/Users/SetActive", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["userId"] = student4UserId,
            ["isActive"] = "false",
            ["__RequestVerificationToken"] = usersToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, deactivateResp.StatusCode);

        // Deactivated student4 cannot log in even with valid DemoPassword (BR-13)
        var client4 = factory.CreateBrowserClient();
        var loginToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(client4, "/Account/Login");
        var loginResp = await client4.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = "student4@smartcenter.local",
            ["Password"] = DbSeeder.DemoPassword,
            ["__RequestVerificationToken"] = loginToken
        }));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode); // stays on login page, not redirected

        // Lockout after 5 failed attempts on student2 (NFR2)
        var lockClient = factory.CreateBrowserClient();
        for (var i = 0; i < 5; i++)
        {
            var tok = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(lockClient, "/Account/Login");
            await lockClient.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Email"] = "student2@smartcenter.local",
                ["Password"] = "WrongPass!123",
                ["__RequestVerificationToken"] = tok
            }));
        }

        // 6th attempt even with CORRECT password must be locked out
        var lockedTok = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(lockClient, "/Account/Login");
        var lockedResp = await lockClient.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = "student2@smartcenter.local",
            ["Password"] = DbSeeder.DemoPassword,
            ["__RequestVerificationToken"] = lockedTok
        }));
        Assert.Equal(HttpStatusCode.OK, lockedResp.StatusCode);
        var lockedBody = await lockedResp.Content.ReadAsStringAsync();
        Assert.Contains("locked", lockedBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UploadValidation_BlocksDangerousFilesOverHttpAndHelpers_AndPreventsPathTraversal()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "sc-upload-sec-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var opts = new UploadOptions { MaxFileSizeBytes = 1024 };

            // Helper-level security checks (BR-15)
            await using var exeStream = new MemoryStream(Encoding.UTF8.GetBytes("MZ-fake-exe"));
            var exeRes = await LearningUploadStorage.SaveValidatedLearningFileAsync(exeStream, exeStream.Length, "malware.exe", "application/x-msdownload", tempRoot, UploadCategories.Lectures, opts);
            Assert.False(exeRes.Ok);

            await using var svgStream = new MemoryStream(Encoding.UTF8.GetBytes("<svg><script>alert(1)</script></svg>"));
            var svgRes = await LearningUploadStorage.SaveValidatedLearningFileAsync(svgStream, svgStream.Length, "xss.svg", "image/svg+xml", tempRoot, UploadCategories.Lectures, opts);
            Assert.False(svgRes.Ok);

            await using var spoofPdf = new MemoryStream(Encoding.UTF8.GetBytes("<script>alert(1)</script>"));
            var spoofRes = await LearningUploadStorage.SaveValidatedLearningFileAsync(spoofPdf, spoofPdf.Length, "bad.pdf", "text/html", tempRoot, UploadCategories.Lectures, opts);
            Assert.False(spoofRes.Ok);

            await using var bigPdf = new MemoryStream(new byte[2048]);
            var bigRes = await LearningUploadStorage.SaveValidatedLearningFileAsync(bigPdf, bigPdf.Length, "big.pdf", "application/pdf", tempRoot, UploadCategories.Lectures, opts);
            Assert.False(bigRes.Ok);

            // Null content type on UploadValidationHelper (regression check for BUG-002)
            var formFileNullMime = new FormFile(new MemoryStream(new byte[] { 1, 2, 3 }), 0, 3, "PhotoFile", "avatar.png")
            {
                Headers = new HeaderDictionary()
            };
            var nullMimeRes = await UploadValidationHelper.SaveValidatedFileAsync(formFileNullMime, tempRoot, UploadCategories.Photos, opts, imageOnly: true);
            Assert.False(nullMimeRes.Ok);

            // Path traversal filename saves under randomized Guid filename inside uploads/
            await using var goodPdf = new MemoryStream(Encoding.UTF8.GetBytes("%PDF-1.4\n"));
            var goodRes = await LearningUploadStorage.SaveValidatedLearningFileAsync(goodPdf, goodPdf.Length, "../../evil.pdf", "application/pdf", tempRoot, UploadCategories.Lectures, opts);
            Assert.True(goodRes.Ok);
            Assert.DoesNotContain("..", goodRes.RelativePath!);
            Assert.StartsWith("/uploads/lectures/", goodRes.RelativePath!);

            // ResolveSafeUploadFile blocks traversal outside uploads root
            var traversal = LearningUploadStorage.ResolveSafeUploadFile(tempRoot, "/uploads/../../appsettings.json");
            Assert.False(traversal.Exists);

            // HTTP-level multipart upload rejection on Settings (Admin uploading .exe logo)
            using var factory = new SmartCenterWebAppFactory();
            var admin = await factory.CreateAuthenticatedClientAsync("admin@smartcenter.local");
            var settingsToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(admin, "/Settings");

            using var multipart = new MultipartFormDataContent();
            multipart.Add(new StringContent("Smart Center"), "Name");
            multipart.Add(new StringContent("#1D4ED8"), "PrimaryColor");
            multipart.Add(new StringContent("#0F766E"), "SecondaryColor");
            multipart.Add(new StringContent("EGP"), "CurrencyLabel");
            multipart.Add(new StringContent(settingsToken), "__RequestVerificationToken");
            var badLogo = new ByteArrayContent(Encoding.UTF8.GetBytes("MZ-bad"));
            badLogo.Headers.ContentType = MediaTypeHeaderValue.Parse("application/x-msdownload");
            multipart.Add(badLogo, "LogoFile", "trojan.exe");

            var uploadResp = await admin.PostAsync("/Settings", multipart);
            Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode); // validation failed -> stayed on form, no redirect
            Assert.Empty(Directory.GetFiles(Path.Combine(factory.TempWebRoot, "uploads"), "*", SearchOption.AllDirectories));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task AntiForgery_MissingTokenOnFormAndJsonPosts_Returns400_AndInvalidWebhookHmacReturns401()
    {
        using var factory = new SmartCenterWebAppFactory();

        // Anonymous form POST without AntiForgery token -> 400
        var anon = factory.CreateBrowserClient();
        var badReg = await anon.PostAsync("/Home/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["FullName"] = "No Token",
            ["Email"] = "notoken@test.local",
            ["Phone"] = "01000000000"
        }));
        Assert.Equal(HttpStatusCode.BadRequest, badReg.StatusCode);

        // Authenticated form POSTs without AntiForgery token -> 400
        var admin = await factory.CreateAuthenticatedClientAsync("admin@smartcenter.local");
        var badLogout = await admin.PostAsync("/Account/Logout", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, badLogout.StatusCode);

        var badBackup = await admin.PostAsync("/Backup/Export", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, badBackup.StatusCode);

        // Authenticated JSON POST endpoints without RequestVerificationToken header -> 400
        var badQr = await admin.PostAsJsonAsync("/Attendance/QrCheckIn", new { sessionId = 1, qrToken = "abc" });
        Assert.Equal(HttpStatusCode.BadRequest, badQr.StatusCode);

        var badSummarize = await admin.PostAsJsonAsync("/AiInsights/SummarizeLecture", new { lectureId = (int?)null, text = "Hello world" });
        Assert.Equal(HttpStatusCode.BadRequest, badSummarize.StatusCode);

        var student = await factory.CreateAuthenticatedClientAsync("student1@smartcenter.local");
        var badAutosave = await student.PostAsJsonAsync("/Quizzes/Autosave", new { attemptId = 1, questionId = 1, selectedOptionId = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, badAutosave.StatusCode);

        // External webhook with invalid HMAC -> 401 Unauthorized (BR-11)
        var webhookResp = await anon.PostAsync("/PaymentWebhook/Paymob?hmac=invalidhmac",
            new StringContent("{\"providerTransactionId\":\"MOCK-FAKE\",\"isPaid\":true,\"amount\":100}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, webhookResp.StatusCode);
    }

    private static HttpClient CreateAutoFollowClient(SmartCenterWebAppFactory factory, HttpClient _)
        => factory.CreateBrowserClient(allowAutoRedirect: true);

    private static async Task<HttpStatusCode> ResolveAccessDeniedStatusAsync(HttpClient client, HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.Redirect)
        {
            var location = response.Headers.Location?.ToString() ?? string.Empty;
            if (location.Contains("AccessDenied", StringComparison.OrdinalIgnoreCase))
            {
                var denied = await client.GetAsync(location);
                return denied.StatusCode;
            }
        }
        return response.StatusCode;
    }
}
