using Invokable.Service;
using Invokable.WebService;
using Invokable.WebService.Authentication;
using Invokable.WebService.Dashboard.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Invokable.WebService.Dashboard.Endpoints;

/// <summary>Maps the data endpoints of the dashboard below its base path.</summary>
/// <remarks>The endpoints resolve the Invokable job services from the request scope of the host application's container.</remarks>
internal static class DashboardDataEndpoints
{
    /// <summary>Maps the data endpoints of the dashboard.</summary>
    /// <param name="endpoints">The endpoint route builder of the web service pipeline.</param>
    /// <param name="basePath">The base path of the dashboard, for example "/dashboard".</param>
    /// <param name="authorizationPolicy">The authorization policy required by the endpoints, or <see langword="null"/> when the endpoints are open.</param>
    public static void Map(IEndpointRouteBuilder endpoints, string basePath, string? authorizationPolicy)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var jobs = endpoints.MapGet(basePath + "/api/jobs", async context =>
        {
            var jobService = context.RequestServices.GetRequiredService<IJobService>();
            var jobTaskService = context.RequestServices.GetRequiredService<IJobTaskService>();

            var jobs = jobService
                .ReadAll()
                .Select(job => DashboardJobDto.FromJob(job, jobTaskService.ReadTasks(job)))
                .ToArray();

            await context.Response.WriteAsJsonAsync(jobs, WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
        });

        var tasks = endpoints.MapGet(basePath + "/api/jobs/{jobId}/tasks", async context =>
        {
            var jobId = context.Request.RouteValues["jobId"] as string ?? string.Empty;
            var jobService = context.RequestServices.GetRequiredService<IJobService>();
            var jobTaskService = context.RequestServices.GetRequiredService<IJobTaskService>();

            var job = jobService.Find(jobId);
            if (job is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            var limit = ParseLimit(context.Request.Query["limit"]);
            var jobTasks = jobTaskService
                .ReadTasks(job)
                .OrderByDescending(task => task.SignalDate)
                .Take(limit)
                .Select(DashboardJobTaskDto.FromJobTask)
                .ToArray();

            await context.Response.WriteAsJsonAsync(jobTasks, WebServiceJsonOptions.SerializerOptions, context.RequestAborted);
        });

        if (authorizationPolicy is not null)
        {
            jobs.RequireAuthorization(authorizationPolicy);
            tasks.RequireAuthorization(authorizationPolicy);
        }
    }

    private static int ParseLimit(string? limit)
    {
        return int.TryParse(limit, out var parsed) && parsed > 0 ? parsed : 10;
    }
}
