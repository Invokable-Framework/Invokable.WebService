using Invokable.Observability;
using Invokable.WebService.Abstractions.Authentication;
using Invokable.WebService.Abstractions.Configuration;
using Invokable.WebService.Dashboard.Configuration;
using Invokable.WebService.Dashboard.Endpoints;
using Invokable.WebService.Dashboard.Events;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace Invokable.WebService.Dashboard.Extensions;

/// <summary>Adds the dashboard UI to a web service.</summary>
public static class WebServiceConfigurationBuilderDashboardExtensions
{
    private const string FeatureName = "Invokable.WebService.Dashboard";
    private const string IndexResourceName = "Invokable.WebService.Dashboard.Assets.index.html";
    private const string ScriptResourceName = "Invokable.WebService.Dashboard.Assets.app.js";
    private const string StyleResourceName = "Invokable.WebService.Dashboard.Assets.style.css";

    /// <summary>Adds the dashboard of Invokable.WebService to the web service.</summary>
    /// <param name="builder">The web service configuration builder receiving the dashboard.</param>
    /// <param name="configure">An optional callback that configures the dashboard and its authentication.</param>
    /// <returns>The same builder, allowing additional registrations to be chained.</returns>
    /// <remarks>The dashboard serves its UI below its base path (default "/") and its data endpoints below the fixed prefix "/api/dashboard"; it does not require the REST API package. The Invokable job services of the host application must be registered.</remarks>
    public static InvokableWebServiceConfigurationBuilder AddDashboard(this InvokableWebServiceConfigurationBuilder builder, Action<DashboardConfigurationBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.TryAddFeature(FeatureName))
        {
            return builder;
        }

        var dashboard = new DashboardConfigurationBuilder(builder, new DashboardOptions());
        configure?.Invoke(dashboard);

        builder.AddServices(services =>
        {
            services.AddSingleton<DashboardEventService>();
            services.AddSingleton<DashboardEventFanOutHandler>();
            services.AddSingleton<IInvokableEventHandler<JobExecutionEvent>>(serviceProvider => serviceProvider.GetRequiredService<DashboardEventFanOutHandler>());
            services.AddSingleton<IInvokableEventHandler<JobTaskJournalEvent>>(serviceProvider => serviceProvider.GetRequiredService<DashboardEventFanOutHandler>());
        });

        var healthEndpointPath = string.IsNullOrWhiteSpace(builder.HealthEndpointPath) ? "/health" : builder.HealthEndpointPath;
        var requireAuthorization = dashboard.AuthenticationConfigured;

        builder.MapEndpoints(endpoints => MapDashboardEndpoints(endpoints, dashboard.Options, healthEndpointPath, requireAuthorization ? WebServicePolicies.Dashboard : null));

        return builder;
    }

    private static void MapDashboardEndpoints(IEndpointRouteBuilder endpoints, DashboardOptions options, string healthEndpointPath, string? authorizationPolicy)
    {
        var assembly = typeof(WebServiceConfigurationBuilderDashboardExtensions).Assembly;
        var basePath = (options.Path ?? string.Empty).Trim().TrimEnd('/');
        var indexPath = basePath.Length == 0 ? "/" : basePath;

        var index = endpoints.MapGet(indexPath, context => ServeIndexAsync(context, assembly, options, basePath, healthEndpointPath));
        var script = endpoints.MapGet(basePath + "/app.js", context => ServeResourceAsync(context, assembly, ScriptResourceName, "application/javascript; charset=utf-8"));
        var style = endpoints.MapGet(basePath + "/style.css", context => ServeResourceAsync(context, assembly, StyleResourceName, "text/css; charset=utf-8"));
        DashboardDataEndpoints.Map(endpoints, authorizationPolicy);

        if (authorizationPolicy is not null)
        {
            index.RequireAuthorization(authorizationPolicy);
            script.RequireAuthorization(authorizationPolicy);
            style.RequireAuthorization(authorizationPolicy);
        }
    }

    private static async Task ServeIndexAsync(HttpContext context, Assembly assembly, DashboardOptions options, string basePath, string healthEndpointPath)
    {
        var html = await ReadResourceTextAsync(assembly, IndexResourceName, context.RequestAborted);

        html = html
            .Replace("{{title}}", options.Title)
            .Replace("{{base}}", basePath + "/")
            .Replace("{{healthPath}}", healthEndpointPath);

        context.Response.Headers.CacheControl = "no-cache";
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(html, context.RequestAborted);
    }

    private static async Task ServeResourceAsync(HttpContext context, Assembly assembly, string resourceName, string contentType)
    {
        await using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.Headers.CacheControl = "no-cache";
        context.Response.ContentType = contentType;
        await stream.CopyToAsync(context.Response.Body, context.RequestAborted);
    }

    private static async Task<string> ReadResourceTextAsync(Assembly assembly, string resourceName, CancellationToken cancellationToken)
    {
        var stream = assembly.GetManifestResourceStream(resourceName) ?? throw new InvalidOperationException($"The embedded resource '{resourceName}' is missing.");

        await using var resource = stream;
        using var reader = new StreamReader(resource);

        return await reader.ReadToEndAsync(cancellationToken);
    }
}
