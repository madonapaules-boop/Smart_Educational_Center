using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Enums;
using SmartCenter.DAL.Seed;
using Xunit;

namespace SmartCenter.Tests;

public class T3_4_IntegrationFlowTests
{
    [Fact]
    public async Task PublicWebsite_BrowsingHasZeroPii_AndRegistrationApprovalFlow_WorksEndToEnd()
    {
        using var factory = new SmartCenterWebAppFactory();
        var anon = factory.CreateBrowserClient(allowAutoRedirect: true);

        foreach (var route in new[] { "/", "/Home/Courses", "/Home/Teachers", "/Home/Schedule", "/Home/Contact", "/Home/Register" })
        {
            var resp = await anon.GetAsync(route);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var html = await resp.Content.ReadAsStringAsync();
            // Ensure zero student PII leaks on public pages
            Assert.DoesNotContain("SC-2026-001", html);
            Assert.DoesNotContain("student1@smartcenter.local", html);
            Assert.DoesNotContain("parent1@smartcenter.local", html);
        }

        // Visitor submits registration request
        var regToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(anon, "/Home/Register");
        var regResp = await anon.PostAsync("/Home/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["FullName"] = "Nourhan Applicant",
            ["Email"] = "nourhan.qa@smartcenter.local",
            ["Phone"] = "01088887777",
            ["RequestedRole"] = nameof(RoleName.Student),
            ["Notes"] = "Math Group",
            ["__RequestVerificationToken"] = regToken
        }));
        Assert.Equal(HttpStatusCode.OK, regResp.StatusCode); // followed redirect to /

        // Admin approves the registration request
        var admin = await factory.CreateAuthenticatedClientAsync("admin@smartcenter.local");
        int reqId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var req = await db.RegistrationRequests.FirstAsync(r => r.Email == "nourhan.qa@smartcenter.local");
            reqId = req.Id;
        }

        var approveToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(admin, "/RegistrationRequests");
        var approveResp = await admin.PostAsync("/RegistrationRequests/Approve", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["id"] = reqId.ToString(),
            ["assignedRole"] = nameof(RoleName.Student),
            ["__RequestVerificationToken"] = approveToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, approveResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var req = await db.RegistrationRequests.FindAsync(reqId);
            Assert.Equal(RegistrationStatus.Approved, req!.Status);
            Assert.True(await db.Users.AnyAsync(u => u.Email == "nourhan.qa@smartcenter.local"));
        }

        Assert.Contains(factory.EmailRecorder.SentMessages, m => m.To == "nourhan.qa@smartcenter.local");
    }

    [Theory]
    [InlineData("admin@smartcenter.local")]
    [InlineData("teacher1@smartcenter.local")]
    [InlineData("assistant1@smartcenter.local")]
    [InlineData("student1@smartcenter.local")]
    [InlineData("parent1@smartcenter.local")]
    public async Task AllFiveRoles_CanSignIn_ViewDashboard_AndLogout(string email)
    {
        using var factory = new SmartCenterWebAppFactory();
        var client = await factory.CreateAuthenticatedClientAsync(email);

        var dash = await client.GetAsync("/Dashboard");
        Assert.Equal(HttpStatusCode.OK, dash.StatusCode);

        var logoutToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(client, "/Dashboard");
        var logout = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = logoutToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        var afterLogout = await client.GetAsync("/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, afterLogout.StatusCode);
        Assert.Contains("/Account/Login", afterLogout.Headers.Location?.ToString());
    }

    [Fact]
    public async Task AttendanceFlow_TeacherMarksStudentAbsent_NotifiesParentInApp()
    {
        using var factory = new SmartCenterWebAppFactory();
        var teacher = await factory.CreateAuthenticatedClientAsync("teacher1@smartcenter.local");

        int sessionId;
        int student1Id;
        string parent1UserId;
        int initialNotifCount;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var sess = await db.Sessions.OrderBy(s => s.Id).FirstAsync();
            sessionId = sess.Id;
            var st1 = await db.Students.FirstAsync(s => s.StudentCode == "SC-2026-001");
            student1Id = st1.Id;
            parent1UserId = (await db.Users.FirstAsync(u => u.Email == "parent1@smartcenter.local")).Id;
            initialNotifCount = await db.Notifications.CountAsync(n => n.UserId == parent1UserId);
        }

        var token = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(teacher, $"/Attendance/Take?sessionId={sessionId}");
        var post = await teacher.PostAsync("/Attendance/Take", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["SessionId"] = sessionId.ToString(),
            ["Rows[0].StudentId"] = student1Id.ToString(),
            ["Rows[0].Status"] = nameof(AttendanceStatus.Absent),
            ["Rows[0].Notes"] = "QA Absence Test",
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var newCount = await db.Notifications.CountAsync(n => n.UserId == parent1UserId);
            Assert.True(newCount > initialNotifCount);
        }
    }

    [Fact]
    public async Task QuizAttemptFlow_StudentStartsAutosavesAndSubmits_ReceivesAutoGradedResult()
    {
        using var factory = new SmartCenterWebAppFactory();
        var student = await factory.CreateAuthenticatedClientAsync("student2@smartcenter.local");

        int quizId;
        int questionId;
        int correctOptionId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var quiz = await db.Quizzes.Include(q => q.QuizQuestions).FirstAsync();
            quizId = quiz.Id;
            questionId = quiz.QuizQuestions.First().QuestionId;
            correctOptionId = await db.QuestionOptions
                .Where(o => o.QuestionId == questionId && o.IsCorrect)
                .Select(o => o.Id)
                .FirstAsync();
        }

        var detailsToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(student, $"/Quizzes/Details/{quizId}");
        var startResp = await student.PostAsync($"/Quizzes/Start/{quizId}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = detailsToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, startResp.StatusCode);
        var takeLocation = startResp.Headers.Location!.ToString();
        Assert.Contains("/Quizzes/Take", takeLocation);

        var attemptId = int.Parse(takeLocation.Split("attemptId=")[1]);
        var takeToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(student, takeLocation);

        var autosaveReq = new HttpRequestMessage(HttpMethod.Post, "/Quizzes/Autosave")
        {
            Content = JsonContent.Create(new
            {
                attemptId,
                questionId,
                selectedOptionId = correctOptionId,
                writtenAnswer = (string?)null
            })
        };
        autosaveReq.Headers.Add("RequestVerificationToken", takeToken);
        var autosaveResp = await student.SendAsync(autosaveReq);
        Assert.Equal(HttpStatusCode.OK, autosaveResp.StatusCode);

        var submitResp = await student.PostAsync("/Quizzes/Submit", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["AttemptId"] = attemptId.ToString(),
            ["__RequestVerificationToken"] = takeToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, submitResp.StatusCode);
        Assert.Contains("/Quizzes/Result", submitResp.Headers.Location!.ToString());

        var resultPage = await student.GetAsync(submitResp.Headers.Location.ToString());
        Assert.Equal(HttpStatusCode.OK, resultPage.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var attempt = await db.QuizAttempts.FindAsync(attemptId);
            Assert.Equal(AttemptStatus.Graded, attempt!.Status);
            Assert.Equal(5m, attempt.TotalScore);
        }
    }

    [Fact]
    public async Task ParentPortal_OnlineMockPayment_WebhookIdempotency_AndProgressPdf_WorkEndToEnd()
    {
        using var factory = new SmartCenterWebAppFactory();
        var parent2 = await factory.CreateAuthenticatedClientAsync("parent2@smartcenter.local");

        int subPoorId;
        int student3Id;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var s3 = await db.Students.FirstAsync(s => s.StudentCode == "SC-2026-003");
            student3Id = s3.Id;
            subPoorId = (await db.Subscriptions.FirstAsync(s => s.StudentId == s3.Id)).Id;
        }

        // Progress PDF for own child succeeds
        var pdfResp = await parent2.GetAsync($"/Reports/StudentProgressPdf?studentId={student3Id}");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        Assert.Equal("application/pdf", pdfResp.Content.Headers.ContentType?.MediaType);
        Assert.True((await pdfResp.Content.ReadAsByteArrayAsync()).Length > 100);

        // Initiate online payment from Parent/Dues
        var duesToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(parent2, "/Parent/Dues");
        var payResp = await parent2.PostAsync("/Parent/PayDue", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["subscriptionId"] = subPoorId.ToString(),
            ["amount"] = "400",
            ["__RequestVerificationToken"] = duesToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, payResp.StatusCode);
        var checkoutUrl = payResp.Headers.Location!.ToString();
        Assert.Contains("/PaymentWebhook/MockCheckout", checkoutUrl);

        var txId = Uri.UnescapeDataString(checkoutUrl.Split("txId=")[1].Split('&')[0]);
        var checkoutToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(parent2, checkoutUrl);

        var completeResp = await parent2.PostAsync("/PaymentWebhook/MockComplete", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["txId"] = txId,
            ["amount"] = "400",
            ["succeed"] = "true",
            ["__RequestVerificationToken"] = checkoutToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, completeResp.StatusCode);
        var returnLocation = completeResp.Headers.Location!.ToString();
        Assert.Contains("succeeded=True", returnLocation);

        // Replay the same webhook via /PaymentWebhook/Paymob -> idempotent, must NOT create duplicate completed payments
        var payload = JsonSerializer.Serialize(new { providerTransactionId = txId, isPaid = true, amount = 400m });
        string hmac;
        using (var scope = factory.Services.CreateScope())
        {
            var mockGw = scope.ServiceProvider.GetRequiredService<SmartCenter.BLL.Services.MockPaymentGateway>();
            hmac = mockGw.ComputeSignature(payload);
        }

        var replayClient = factory.CreateBrowserClient();
        var replayReq = new HttpRequestMessage(HttpMethod.Post, $"/PaymentWebhook/Paymob?hmac={Uri.EscapeDataString(hmac)}")
        {
            Content = new StringContent(payload, System.Text.Encoding.UTF8, "application/json")
        };
        var replayResp = await replayClient.SendAsync(replayReq);
        Assert.Equal(HttpStatusCode.OK, replayResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var sub = await db.Subscriptions.FindAsync(subPoorId);
            Assert.Equal(SubscriptionStatus.Paid, sub!.Status);
            var completedPayments = await db.Payments.CountAsync(p => p.SubscriptionId == subPoorId && p.Status == PaymentStatus.Completed);
            Assert.Equal(1, completedPayments);
        }
    }

    [Fact]
    public async Task AiAndAdminTools_InsightsRefresh_SummarizeLecture_StudyPlan_BackupAndCulture_Work()
    {
        using var factory = new SmartCenterWebAppFactory();
        var admin = await factory.CreateAuthenticatedClientAsync("admin@smartcenter.local");

        var refreshToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(admin, "/AiInsights");
        var refreshResp = await admin.PostAsync("/AiInsights/RefreshAll", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = refreshToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, refreshResp.StatusCode);

        var summarizeReq = new HttpRequestMessage(HttpMethod.Post, "/AiInsights/SummarizeLecture")
        {
            Content = JsonContent.Create(new
            {
                lectureId = (int?)null,
                text = "Calculus derivatives measure instantaneous rate of change. Integration computes area under curves. Limits define continuity rigorously."
            })
        };
        summarizeReq.Headers.Add("RequestVerificationToken", refreshToken);
        var sumResp = await admin.SendAsync(summarizeReq);
        Assert.Equal(HttpStatusCode.OK, sumResp.StatusCode);
        var sumJson = await sumResp.Content.ReadAsStringAsync();
        Assert.Contains("Local", sumJson);

        // Backup export returns valid ZIP
        var backupToken = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(admin, "/Backup");
        var backupResp = await admin.PostAsync("/Backup/Export", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = backupToken
        }));
        Assert.Equal(HttpStatusCode.OK, backupResp.StatusCode);
        Assert.Equal("application/zip", backupResp.Content.Headers.ContentType?.MediaType);

        // Student study plan
        var student = await factory.CreateAuthenticatedClientAsync("student3@smartcenter.local");
        var planResp = await student.GetAsync("/AiInsights/StudyPlan");
        Assert.Equal(HttpStatusCode.OK, planResp.StatusCode);

        // Culture switch en/ar sets cookie
        var cultureResp = await admin.PostAsync("/Culture/SetCulture", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["culture"] = "en",
            ["returnUrl"] = "/Dashboard",
            ["__RequestVerificationToken"] = refreshToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, cultureResp.StatusCode);
        Assert.Contains(cultureResp.Headers.GetValues("Set-Cookie"), c => c.Contains(".AspNetCore.Culture"));
    }
}
