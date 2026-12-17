using Invokable.Configuration;
using Invokable.WebService.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Invokable.WebService;

public class DashboardIntegrationTests
{
    [Test]
    public async Task GetDashboard_returns_the_html_page()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.GetAsync("/");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/html"));
        var html = await response.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("<html"));
        Assert.That(html, Does.Contain("Invokable Dashboard"));
    }

    [Test]
    public async Task Assets_are_served_with_content_types()
    {
        using var fixture = CreateWebHost();

        var script = await fixture.HttpClient.GetAsync("/app.js");
        Assert.That(script.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(script.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/javascript"));

        var style = await fixture.HttpClient.GetAsync("/style.css");
        Assert.That(style.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(style.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/css"));
    }

    [Test]
    public async Task Dashboard_works_without_the_rest_api()
    {
        using var fixture = CreateWebHost();

        var jobs = await fixture.HttpClient.GetAsync("/api/dashboard/jobs");
        Assert.That(jobs.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var parsed = await jobs.Content.ReadFromJsonAsync<JsonElement>();
        var ids = parsed.EnumerateArray().Select(job => job.GetProperty("id").GetString()).ToArray();
        Assert.That(ids, Does.Contain("echo"));

        var tasks = await fixture.HttpClient.GetAsync("/api/dashboard/jobs/echo/tasks");
        Assert.That(tasks.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var restApi = await fixture.HttpClient.GetAsync("/api/jobs");
        Assert.That(restApi.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        var dashboard = await fixture.HttpClient.GetAsync("/");
        Assert.That(dashboard.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Dashboard_and_RestAPI_work_side_by_side()
    {
        var port = GetFreePort();
        var hostBuilder = Host.CreateApplicationBuilder();
        hostBuilder.Services.AddInvokable(configure =>
        {
            configure.ConfigureJobs(TestJobs.Register);
            configure.AddWebService(port, webService =>
            {
                webService.AddRestAPI();
                webService.AddDashboard();
            });
        });

        using var host = hostBuilder.Build();
        host.Start();
        using var httpClient = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}") };

        var restJobs = await httpClient.GetAsync("/api/jobs");
        Assert.That(restJobs.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var execute = await httpClient.PostAsJsonAsync("/api/jobs/echo/execute", new { arguments = new { message = "hello" } });
        Assert.That(execute.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var dashboardTasks = await httpClient.GetAsync("/api/dashboard/jobs/echo/tasks");
        Assert.That(dashboardTasks.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var jobTasks = await dashboardTasks.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(jobTasks.GetArrayLength(), Is.GreaterThanOrEqualTo(1));
        Assert.That(jobTasks[0].GetProperty("status").GetString(), Is.EqualTo("Completed"));

        var dashboardJobs = await httpClient.GetAsync("/api/dashboard/jobs");
        Assert.That(dashboardJobs.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Dashboard_supports_a_custom_path_and_title()
    {
        var port = GetFreePort();
        var hostBuilder = Host.CreateApplicationBuilder();
        hostBuilder.Services.AddInvokable(configure =>
        {
            configure.ConfigureJobs(TestJobs.Register);
            configure.AddWebService(port, webService => webService.AddDashboard(dashboard =>
            {
                dashboard.Options.Path = "/status";
                dashboard.Options.Title = "My Status";
            }));
        });

        using var host = hostBuilder.Build();
        host.Start();
        using var httpClient = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}") };

        var dashboard = await httpClient.GetAsync("/status");
        Assert.That(dashboard.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var html = await dashboard.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("My Status"));

        var script = await httpClient.GetAsync("/status/app.js");
        Assert.That(script.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var data = await httpClient.GetAsync("/api/dashboard/jobs");
        Assert.That(data.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Dashboard_streams_job_events_over_sse()
    {
        var port = GetFreePort();
        var hostBuilder = Host.CreateApplicationBuilder();
        hostBuilder.Services.AddInvokable(configure =>
        {
            configure.ConfigureJobs(TestJobs.Register);
            configure.AddWebService(port, webService =>
            {
                webService.AddRestAPI();
                webService.AddDashboard();
            });
        });

        using var host = hostBuilder.Build();
        host.Start();
        using var httpClient = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}"), Timeout = Timeout.InfiniteTimeSpan };
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        using var stream = await httpClient.GetStreamAsync("/api/dashboard/events", cancellation.Token);
        using var reader = new StreamReader(stream);

        var execute = await httpClient.PostAsJsonAsync("/api/jobs/echo/execute", new { arguments = new { message = "hello" } }, cancellation.Token);
        Assert.That(execute.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        string? eventName = null;
        string? payload = null;
        while (true)
        {
            var line = await reader.ReadLineAsync(cancellation.Token);
            if (line is null)
            {
                break;
            }

            if (line.StartsWith("event: ", StringComparison.Ordinal))
            {
                eventName = line["event: ".Length..];
                payload = null;
            }
            else if (line.StartsWith("data: ", StringComparison.Ordinal))
            {
                payload = line["data: ".Length..];
            }
            else if (line.Length == 0 && payload is not null && (payload.Contains("Started") || payload.Contains("Completed")))
            {
                break;
            }
        }

        Assert.That(eventName, Is.EqualTo("job"));
        Assert.That(payload, Is.Not.Null);
        Assert.That(payload, Does.Contain("echo"));
    }

    [Test]
    public async Task Dashboard_requires_authentication_for_the_event_stream()
    {
        var port = GetFreePort();
        var hostBuilder = Host.CreateApplicationBuilder();
        hostBuilder.Services.AddInvokable(configure =>
        {
            configure.ConfigureJobs(TestJobs.Register);
            configure.AddWebService(port, webService => webService.AddDashboard(dashboard =>
            {
                dashboard.Options.Path = "/status";
                dashboard.UseBasicAuthentication(options =>
                {
                    options.Realm = "Invokable";
                    options.Validator = new TestCredentialValidator();
                });
            }));
        });

        using var host = hostBuilder.Build();
        host.Start();
        using var httpClient = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}") };

        var unauthenticated = await httpClient.GetAsync("/api/dashboard/events");
        Assert.That(unauthenticated.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));

        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes("user:password")));

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/events");
        using var authenticated = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        Assert.That(authenticated.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(authenticated.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/event-stream"));
    }

    private static WebHostFixture CreateWebHost()
    {
        var port = GetFreePort();
        var hostBuilder = Host.CreateApplicationBuilder();

        hostBuilder.Services.AddInvokable(configure =>
        {
            configure.ConfigureJobs(TestJobs.Register);
            configure.AddWebService(port, webService => webService.AddDashboard());
        });

        var host = hostBuilder.Build();
        host.Start();

        return new WebHostFixture(host, port);
    }

    [Test]
    public async Task Dashboard_requires_basic_authentication_when_configured()
    {
        var port = GetFreePort();
        var hostBuilder = Host.CreateApplicationBuilder();
        hostBuilder.Services.AddInvokable(configure =>
        {
            configure.ConfigureJobs(TestJobs.Register);
            configure.AddWebService(port, webService => webService.AddDashboard(dashboard =>
            {
                dashboard.Options.Path = "/status";
                dashboard.UseBasicAuthentication(options =>
                {
                    options.Realm = "Invokable";
                    options.Validator = new TestCredentialValidator();
                });
            }));
        });

        using var host = hostBuilder.Build();
        host.Start();
        using var httpClient = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}") };

        var unauthenticated = await httpClient.GetAsync("/status");
        Assert.That(unauthenticated.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(unauthenticated.Headers.WwwAuthenticate.ToString(), Does.Contain("Basic"));

        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes("user:password")));

        var authenticated = await httpClient.GetAsync("/status");
        Assert.That(authenticated.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var data = await httpClient.GetAsync("/api/dashboard/jobs");
        Assert.That(data.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Dashboard_rejects_an_api_key_when_basic_authentication_is_configured()
    {
        var port = GetFreePort();
        var hostBuilder = Host.CreateApplicationBuilder();
        hostBuilder.Services.AddInvokable(configure =>
        {
            configure.ConfigureJobs(TestJobs.Register);
            configure.AddWebService(port, webService =>
            {
                webService.AddRestAPI(api => api.UseApiKey(options => options.Keys.Add("test-key")));
                webService.AddDashboard(dashboard =>
                {
                    dashboard.Options.Path = "/status";
                    dashboard.UseBasicAuthentication(options =>
                    {
                        options.Realm = "Invokable";
                        options.Validator = new TestCredentialValidator();
                    });
                });
            });
        });

        using var host = hostBuilder.Build();
        host.Start();
        using var httpClient = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}") };

        httpClient.DefaultRequestHeaders.Add("X-API-Key", "test-key");
        var withApiKey = await httpClient.GetAsync("/status");
        Assert.That(withApiKey.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));

        var withApiKeyOnData = await httpClient.GetAsync("/api/dashboard/jobs");
        Assert.That(withApiKeyOnData.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));

        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes("user:password")));

        var withBasic = await httpClient.GetAsync("/status");
        Assert.That(withBasic.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var withBasicOnData = await httpClient.GetAsync("/api/dashboard/jobs");
        Assert.That(withBasicOnData.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    private sealed class TestCredentialValidator : IDashboardCredentialValidator
    {
        public Task<bool> ValidateAsync(string userName, string password, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(userName == "user" && password == "password");
        }
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }

    private static class TestJobs
    {
        public static void Register(JobDescriptionCollection jobs)
        {
            jobs.Add((Func<string, string>)(message => message)).Id("echo");
            jobs.Add((Func<int, int, int>)((left, right) => left + right)).Id("add");
        }
    }

    private sealed class WebHostFixture : IDisposable
    {
        private readonly IHost host;

        public WebHostFixture(IHost host, int port)
        {
            this.host = host;
            Port = port;
            HttpClient = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}") };
        }

        public int Port { get; }

        public HttpClient HttpClient { get; }

        public void Dispose()
        {
            HttpClient.Dispose();
            host.Dispose();
        }
    }
}
