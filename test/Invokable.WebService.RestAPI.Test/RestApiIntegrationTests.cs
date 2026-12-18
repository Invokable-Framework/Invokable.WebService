using Invokable.Configuration;
using Invokable.Conditions;
using Invokable.Pipeline;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Invokable.WebService.Abstractions.Extensions;
using Invokable.WebService.RestAPI.Extensions;

namespace Invokable.WebService.RestAPI.Test;

public class RestApiIntegrationTests
{
    [Test]
    public async Task ReadAll_returns_all_registered_jobs()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.GetAsync("/api/jobs");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var jobs = await response.Content.ReadFromJsonAsync<JsonElement>();
        var ids = jobs.EnumerateArray().Select(job => job.GetProperty("id").GetString()).ToArray();
        Assert.That(ids, Does.Contain("echo"));
        Assert.That(ids, Does.Contain("add"));
        Assert.That(ids, Does.Contain("fail"));
        Assert.That(ids, Does.Contain("wait-forever"));
    }

    [Test]
    public async Task Read_returns_the_job_and_unknown_jobs_are_not_found()
    {
        using var fixture = CreateWebHost();

        var found = await fixture.HttpClient.GetAsync("/api/jobs/echo");
        Assert.That(found.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var job = await found.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(job.GetProperty("id").GetString(), Is.EqualTo("echo"));
        Assert.That(job.GetProperty("targetMethod").GetString(), Is.Not.Empty);

        var missing = await fixture.HttpClient.GetAsync("/api/jobs/unknown");
        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Execute_runs_the_job_and_returns_the_result()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/add/execute", new { arguments = new { left = 2, right = 3 } });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var jobTask = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(jobTask.GetProperty("status").GetString(), Is.EqualTo("Completed"));
        Assert.That(jobTask.GetProperty("result").GetInt32(), Is.EqualTo(5));
    }

    [Test]
    public async Task Execute_of_an_unknown_job_is_not_found()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/unknown/execute", new { });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
    [Test]
    public async Task Jobs_expose_the_enabled_state()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.GetAsync("/api/jobs/echo");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(job.GetProperty("enabled").GetBoolean(), Is.True);
    }

    [Test]
    public async Task Disable_skips_executions_until_the_job_is_enabled_again()
    {
        using var fixture = CreateWebHost(builder => builder.ConfigureJobs(jobs =>
            jobs.Add((Action)(() => throw new InvalidOperationException("never"))).Id("switchable").Disabled()));

        var disabled = await fixture.HttpClient.PostAsync("/api/jobs/switchable/disable", null);
        Assert.That(disabled.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var job = await disabled.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(job.GetProperty("enabled").GetBoolean(), Is.False);

        var execution = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/switchable/execute", new { });
        Assert.That(execution.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var jobTask = await execution.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(jobTask.GetProperty("status").GetString(), Is.EqualTo("Skipped"));

        var enabled = await fixture.HttpClient.PostAsync("/api/jobs/switchable/enable", null);
        Assert.That(enabled.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        job = await enabled.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(job.GetProperty("enabled").GetBoolean(), Is.True);
    }

    [Test]
    public async Task Disable_of_an_unknown_job_is_not_found()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.PostAsync("/api/jobs/unknown/disable", null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
    [Test]
    public async Task Update_renames_and_toggles_a_job()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.PatchAsJsonAsync("/api/jobs/echo", new { name = "Echo renamed", enabled = false });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(job.GetProperty("name").GetString(), Is.EqualTo("Echo renamed"));
        Assert.That(job.GetProperty("enabled").GetBoolean(), Is.False);

        var execution = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/echo/execute", new { });
        Assert.That(execution.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var jobTask = await execution.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(jobTask.GetProperty("status").GetString(), Is.EqualTo("Skipped"));

        var enable = await fixture.HttpClient.PatchAsJsonAsync("/api/jobs/echo", new { enabled = true });
        Assert.That(enable.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        job = await enable.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(job.GetProperty("enabled").GetBoolean(), Is.True);
        Assert.That(job.GetProperty("name").GetString(), Is.EqualTo("Echo renamed"));
    }

    [Test]
    public async Task Update_of_an_unknown_job_is_not_found()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.PatchAsJsonAsync("/api/jobs/unknown", new { name = "x" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Update_rejects_an_empty_name()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.PatchAsJsonAsync("/api/jobs/echo", new { name = "   " });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Update_rejects_a_request_without_changes()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.PatchAsJsonAsync("/api/jobs/echo", new { });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Execute_with_wait_false_returns_accepted_and_the_task_can_be_polled()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/echo/execute?wait=false", new { arguments = new { message = "hello" } });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        var accepted = await response.Content.ReadFromJsonAsync<JsonElement>();
        var jobTaskId = accepted.GetProperty("jobTaskId").GetGuid();

        var jobTask = await WaitForTerminalStatusAsync(fixture.HttpClient, jobTaskId);

        Assert.That(jobTask.GetProperty("status").GetString(), Is.EqualTo("Completed"));
        Assert.That(jobTask.GetProperty("result").GetString(), Is.EqualTo("hello"));
    }

    [Test]
    public async Task Execute_requires_an_api_key_when_authentication_is_configured()
    {
        using var fixture = await CreateWebHostWithApiKey("test-key");

        var unauthorized = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/echo/execute", new { });
        Assert.That(unauthorized.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));

        fixture.HttpClient.DefaultRequestHeaders.Add("X-API-Key", "test-key");
        var authorized = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/echo/execute", new { arguments = new { message = "hello" } });
        Assert.That(authorized.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var jobTask = await authorized.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(jobTask.GetProperty("status").GetString(), Is.EqualTo("Completed"));
    }

    [Test]
    public async Task Execute_rejects_an_invalid_api_key()
    {
        using var fixture = await CreateWebHostWithApiKey("test-key");

        fixture.HttpClient.DefaultRequestHeaders.Add("X-API-Key", "wrong-key");
        var response = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/echo/execute", new { });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    private static async Task<WebHostFixture> CreateWebHostWithApiKey(string apiKey)
    {
        var port = GetFreePort();
        var hostBuilder = Host.CreateApplicationBuilder();

        hostBuilder.Services.AddInvokable(builder =>
        {
            builder.ConfigureJobs(TestJobs.Register);
            builder.AddWebService(port, webService =>
            {
                webService.AddRestAPI(api => api.UseApiKey(options => options.Keys.Add(apiKey)));
            });
        });

        var host = hostBuilder.Build();
        host.Start();

        var policyProvider = host.Services.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider>();
        var registeredPolicy = await policyProvider.GetPolicyAsync("Invokable.WebService.RestApi");
        Console.WriteLine($"DIAGNOSTIC: RestApi policy registered: {registeredPolicy is not null}");

        return new WebHostFixture(host, port);
    }

    [Test]
    public async Task Execute_of_a_failing_job_returns_the_error_status()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/fail/execute", new { });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
        var jobTask = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(jobTask.GetProperty("status").GetString(), Is.EqualTo("Failed"));
        Assert.That(jobTask.GetProperty("message").GetString(), Does.Contain("boom"));
    }

    [Test]
    public async Task Cancel_stops_a_running_task()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/wait-forever/execute?wait=false", new { });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        var accepted = await response.Content.ReadFromJsonAsync<JsonElement>();
        var jobTaskId = accepted.GetProperty("jobTaskId").GetGuid();

        var cancelResponse = await fixture.HttpClient.PostAsync($"/api/tasks/{jobTaskId}/cancel", null);

        Assert.That(cancelResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var cancelled = await cancelResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(cancelled.GetProperty("status").GetString(), Is.EqualTo("Cancelled"));
    }

    [Test]
    public async Task Unknown_tasks_are_not_found()
    {
        using var fixture = CreateWebHost();
        var jobTaskId = Guid.NewGuid();

        var read = await fixture.HttpClient.GetAsync($"/api/tasks/{jobTaskId}");
        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        var cancel = await fixture.HttpClient.PostAsync($"/api/tasks/{jobTaskId}/cancel", null);
        Assert.That(cancel.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task ReadTasks_returns_recent_tasks_of_a_job()
    {
        using var fixture = CreateWebHost();

        var execute = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/echo/execute?wait=false", new { arguments = new { message = "hello" } });
        Assert.That(execute.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        var accepted = await execute.Content.ReadFromJsonAsync<JsonElement>();
        var jobTaskId = accepted.GetProperty("jobTaskId").GetGuid();
        await WaitForTerminalStatusAsync(fixture.HttpClient, jobTaskId);

        var response = await fixture.HttpClient.GetAsync("/api/jobs/echo/tasks?limit=5");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var jobTasks = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(jobTasks.GetArrayLength(), Is.GreaterThanOrEqualTo(1));
        Assert.That(jobTasks[0].GetProperty("jobTaskId").GetGuid(), Is.EqualTo(jobTaskId));
        Assert.That(jobTasks[0].GetProperty("status").GetString(), Is.EqualTo("Completed"));
    }

    [Test]
    public async Task Journal_returns_the_entries_of_a_task()
    {
        using var fixture = CreateWebHost();

        var execute = await fixture.HttpClient.PostAsJsonAsync("/api/jobs/echo/execute", new { arguments = new { message = "hello" } });
        Assert.That(execute.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var jobTask = await execute.Content.ReadFromJsonAsync<JsonElement>();
        var jobTaskId = jobTask.GetProperty("jobTaskId").GetGuid();

        var response = await fixture.HttpClient.GetAsync($"/api/tasks/{jobTaskId}/journal");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var entries = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(entries.GetArrayLength(), Is.GreaterThanOrEqualTo(1));
        Assert.That(entries[0].GetProperty("timestamp").GetString(), Is.Not.Empty);
        Assert.That(entries[0].GetProperty("level").GetString(), Is.Not.Empty);
        Assert.That(entries[0].GetProperty("message").GetString(), Is.Not.Empty);
    }

    [Test]
    public async Task Journal_of_an_unknown_task_is_not_found()
    {
        using var fixture = CreateWebHost();

        var response = await fixture.HttpClient.GetAsync($"/api/tasks/{Guid.NewGuid()}/journal");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Pipeline_and_conditions_list_the_registered_components()
    {
        using var fixture = CreateWebHost(configure =>
        {
            configure.AddExecutionMiddleware<TestMiddleware>();
            configure.AddExecutionCondition<TestCondition>();
        });

        var pipeline = await fixture.HttpClient.GetFromJsonAsync<JsonElement>("/api/pipeline/middleware");
        Assert.That(pipeline.GetArrayLength(), Is.EqualTo(1));
        Assert.That(pipeline[0].GetProperty("type").GetString(), Does.Contain("TestMiddleware"));

        var groups = await fixture.HttpClient.GetFromJsonAsync<JsonElement>("/api/execution-conditions/groups");
        Assert.That(groups.GetArrayLength(), Is.EqualTo(1));
        Assert.That(groups[0].GetProperty("type").GetString(), Does.Contain("ExecutionConditionGroup"));
        var conditions = groups[0].GetProperty("conditionTypes");
        Assert.That(conditions.GetArrayLength(), Is.EqualTo(1));
        Assert.That(conditions[0].GetString(), Does.Contain("TestCondition"));
    }

    private static WebHostFixture CreateWebHost(Action<IInvokableConfigurationBuilder>? configure = null)
    {
        var port = GetFreePort();
        var hostBuilder = Host.CreateApplicationBuilder();

        hostBuilder.Services.AddInvokable(builder =>
        {
            builder.ConfigureJobs(TestJobs.Register);
            configure?.Invoke(builder);
            builder.AddWebService(port, webService => webService.AddRestAPI());
        });

        var host = hostBuilder.Build();
        host.Start();

        return new WebHostFixture(host, port);
    }

    private static async Task<JsonElement> WaitForTerminalStatusAsync(HttpClient httpClient, Guid jobTaskId)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var jobTask = await httpClient.GetFromJsonAsync<JsonElement>($"/api/tasks/{jobTaskId}");
            var status = jobTask.GetProperty("status").GetString();
            if (status is "Completed" or "Failed" or "Cancelled" or "Skipped" or "TimedOut")
            {
                return jobTask;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException($"The job task {jobTaskId} did not reach a terminal status in time.");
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
            jobs.Add((Action)(() => throw new InvalidOperationException("boom"))).Id("fail");
            jobs.Add((Func<CancellationToken, Task>)(async cancellationToken => await Task.Delay(Timeout.Infinite, cancellationToken))).Id("wait-forever");
        }
    }

    private sealed class TestMiddleware : IExecutionMiddleware
    {
        public Task InvokeAsync(IExecutionPipelineContext context, AsyncExecutionDelegate next) => next();
    }

    private sealed class TestCondition : IExecutionCondition
    {
        public Task CheckConditionAsync(IExecutionConditionContext context, CancellationToken cancellationToken = default) => Task.CompletedTask;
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
