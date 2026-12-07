using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Seed;

namespace SmartCenter.Tests;

public sealed class RecordingEmailSender : IEmailSender
{
    public List<(string To, string Subject, string HtmlBody)> SentMessages { get; } = [];

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        lock (SentMessages)
        {
            SentMessages.Add((toEmail, subject, htmlBody));
        }
        return Task.CompletedTask;
    }
}

public sealed class SmartCenterWebAppFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly string _tempWebRoot;

    public RecordingEmailSender EmailRecorder { get; } = new();
    public string TempWebRoot => _tempWebRoot;

    public SmartCenterWebAppFactory()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _tempWebRoot = Path.Combine(Path.GetTempPath(), "smartcenter-qa-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_tempWebRoot, "uploads"));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseWebRoot(_tempWebRoot);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));

            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailRecorder);
        });
    }

    public HttpClient CreateBrowserClient(bool allowAutoRedirect = false)
    {
        return CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = allowAutoRedirect,
            HandleCookies = true
        });
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password = DbSeeder.DemoPassword)
    {
        var client = CreateBrowserClient(allowAutoRedirect: false);
        var token = await ExtractAntiForgeryTokenAsync(client, "/Account/Login");

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["RememberMe"] = "false",
            ["__RequestVerificationToken"] = token
        });

        var loginResponse = await client.PostAsync("/Account/Login", form);
        if (loginResponse.StatusCode != HttpStatusCode.Redirect)
        {
            var body = await loginResponse.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"Login failed for {email}: HTTP {(int)loginResponse.StatusCode} {body}");
        }

        return client;
    }

    public static async Task<string> ExtractAntiForgeryTokenAsync(HttpClient client, string getUrl)
    {
        var resp = await client.GetAsync(getUrl);
        var html = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
        {
            var snippet = html.Length > 1200 ? html[..1200] : html;
            throw new HttpRequestException($"GET {getUrl} returned {(int)resp.StatusCode} ({resp.StatusCode}): {snippet}");
        }
        var match = Regex.Match(
            html,
            @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
            RegexOptions.IgnoreCase);

        if (!match.Success)
        {
            match = Regex.Match(
                html,
                @"value=""([^""]+)""[^>]*name=""__RequestVerificationToken""",
                RegexOptions.IgnoreCase);
        }

        if (!match.Success)
            throw new InvalidOperationException($"Anti-forgery token not found in GET {getUrl}");

        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
            try
            {
                if (Directory.Exists(_tempWebRoot))
                    Directory.Delete(_tempWebRoot, recursive: true);
            }
            catch
            {
                // Ignore temp cleanup contention
            }
        }
    }
}
