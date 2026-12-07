using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Seed;
using Xunit;
using Xunit.Abstractions;

namespace SmartCenter.Tests;

public class T3_4_PerformanceTests
{
    private readonly ITestOutputHelper _output;

    public T3_4_PerformanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task HostEndpoints_RespondWithinNfr1Budget_UnderConcurrentRequests()
    {
        using var factory = new FileSqliteWebAppFactory();
        var anon = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = true });
        var admin = await CreateAuthClientAsync(factory, "admin@smartcenter.local");
        var student = await CreateAuthClientAsync(factory, "student1@smartcenter.local");
        var parent = await CreateAuthClientAsync(factory, "parent1@smartcenter.local");

        var targets = new (string Name, HttpClient Client, string Url)[]
        {
            ("Public Home", anon, "/"),
            ("Public Schedule", anon, "/Home/Schedule"),
            ("Admin Dashboard", admin, "/Dashboard"),
            ("Students List", admin, "/Students"),
            ("Student Quizzes", student, "/Quizzes"),
            ("Parent Dues", parent, "/Parent/Dues"),
            ("AI Insights", admin, "/AiInsights")
        };

        // Warm up JIT + EF query plans
        foreach (var (name, client, url) in targets)
        {
            var warm = await client.GetAsync(url);
            if (warm.StatusCode != HttpStatusCode.OK)
            {
                var body = await warm.Content.ReadAsStringAsync();
                throw new InvalidOperationException($"{name} ({url}) returned {(int)warm.StatusCode}: {body[..Math.Min(500, body.Length)]}");
            }
        }

        // Measure 105 requests (15 concurrent rounds x 7 endpoints)
        var latenciesMs = new List<double>();
        var perEndpoint = targets.ToDictionary(t => t.Name, _ => new List<double>());

        for (var round = 0; round < 15; round++)
        {
            var tasks = targets.Select(async target =>
            {
                var sw = Stopwatch.StartNew();
                var resp = await target.Client.GetAsync(target.Url);
                sw.Stop();
                if (resp.StatusCode != HttpStatusCode.OK)
                {
                    var body = await resp.Content.ReadAsStringAsync();
                    throw new InvalidOperationException($"{target.Name} ({target.Url}) failed with {(int)resp.StatusCode}: {body[..Math.Min(400, body.Length)]}");
                }
                return (target.Name, Ms: sw.Elapsed.TotalMilliseconds);
            });

            var results = await Task.WhenAll(tasks);
            foreach (var (name, ms) in results)
            {
                latenciesMs.Add(ms);
                perEndpoint[name].Add(ms);
            }
        }

        latenciesMs.Sort();
        var p50 = latenciesMs[latenciesMs.Count / 2];
        var p95 = latenciesMs[(int)Math.Ceiling(latenciesMs.Count * 0.95) - 1];
        var max = latenciesMs[^1];

        _output.WriteLine($"Total requests: {latenciesMs.Count}, p50={p50:F1}ms, p95={p95:F1}ms, max={max:F1}ms");
        foreach (var kv in perEndpoint)
        {
            var sorted = kv.Value.OrderBy(x => x).ToList();
            _output.WriteLine($"  {kv.Key}: avg={sorted.Average():F1}ms, p95={sorted[(int)Math.Ceiling(sorted.Count * 0.95) - 1]:F1}ms, max={sorted[^1]:F1}ms");
        }

        Assert.True(p95 < 2000.0, $"Expected p95 < 2000ms (NFR1), actual p95={p95:F1}ms, max={max:F1}ms");
    }

    private static async Task<HttpClient> CreateAuthClientAsync(WebApplicationFactory<Program> factory, string email)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        var token = await SmartCenterWebAppFactory.ExtractAntiForgeryTokenAsync(client, "/Account/Login");
        var resp = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = DbSeeder.DemoPassword,
            ["RememberMe"] = "false",
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        return client;
    }

    private sealed class FileSqliteWebAppFactory : WebApplicationFactory<Program>, IDisposable
    {
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"smartcenter-perf-{Guid.NewGuid():N}.db");
        private readonly string _webRoot = Path.Combine(Path.GetTempPath(), $"smartcenter-perf-web-{Guid.NewGuid():N}");

        public FileSqliteWebAppFactory()
        {
            Directory.CreateDirectory(Path.Combine(_webRoot, "uploads"));
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseWebRoot(_webRoot);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite($"Data Source={_dbPath};Mode=ReadWriteCreate;Default Timeout=10"));
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender, RecordingEmailSender>();
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch { }
                try { if (Directory.Exists(_webRoot)) Directory.Delete(_webRoot, recursive: true); } catch { }
            }
        }
    }
}
