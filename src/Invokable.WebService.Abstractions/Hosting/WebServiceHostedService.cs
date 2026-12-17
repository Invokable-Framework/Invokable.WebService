using Invokable.WebService.Abstractions.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Invokable.WebService.Abstractions.Hosting;

/// <summary>Starts and stops the web server inside the application's generic host.</summary>
/// <remarks>The service composes the request pipeline over the application's service provider, so endpoints and controllers share the DI container of the host application.</remarks>
public sealed class WebServiceHostedService : IHostedService
{
    private readonly IServiceProvider serviceProvider;
    private readonly IServer server;
    private readonly InvokableWebServiceConfigurationBuilder configuration;
    private readonly ILogger<WebServiceHostedService> logger;

    /// <summary>Creates the hosted service.</summary>
    /// <param name="serviceProvider">The application service provider shared with the host application.</param>
    /// <param name="server">The web server hosting the request pipeline.</param>
    /// <param name="configuration">The web service configuration containing the endpoint contributions.</param>
    /// <param name="logger">The logger of the hosted service.</param>
    public WebServiceHostedService(
        IServiceProvider serviceProvider,
        IServer server,
        InvokableWebServiceConfigurationBuilder configuration,
        ILogger<WebServiceHostedService> logger)
    {
        this.serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        this.server = server ?? throw new ArgumentNullException(nameof(server));
        this.configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Composes the request pipeline and starts the web server.</summary>
    /// <param name="cancellationToken">A token that can cancel the start.</param>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var pipelineBuilder = new WebServicePipelineBuilder(serviceProvider);

        // Unhandled exceptions produce a JSON error response; details are logged only.
        pipelineBuilder.Use(async (context, next) =>
        {
            try
            {
                await next();
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Unhandled exception while processing {Method} {Path}.", context.Request.Method, context.Request.Path);

                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    await context.Response.WriteAsJsonAsync(new { status = 500, message = "An unexpected error occurred." });
                }
            }
        });

        // Every request receives a scope from the application's service provider.
        pipelineBuilder.Use(async (context, next) =>
        {
            await using var scope = serviceProvider.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            context.RequestServices = scope.ServiceProvider;
            await next();
        });

        pipelineBuilder.UseRouting();

        // Pipeline contributions (for example authentication) apply after routing and before the endpoints.
        logger.LogInformation("Applying {PipelineConfigurationCount} pipeline contributions.", configuration.PipelineConfigurationCount);
        configuration.ApplyPipelineConfigurations(pipelineBuilder);

        pipelineBuilder.UseEndpoints(endpoints =>
        {
            MapHealthEndpoint(endpoints);
            configuration.ApplyEndpoints(endpoints);
        });

        await server.StartAsync(new HostingHttpApplication(pipelineBuilder.Build()), cancellationToken);

        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses;
        if (addresses is { Count: > 0 })
        {
            logger.LogInformation("Web service listening on {Addresses}", string.Join("; ", addresses));
        }
    }

    /// <summary>Stops the web server.</summary>
    /// <param name="cancellationToken">A token that can cancel the stop.</param>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await server.StopAsync(cancellationToken);

        logger.LogInformation("Web service stopped.");
    }

    private void MapHealthEndpoint(IEndpointRouteBuilder endpoints)
    {
        var healthEndpointPath = string.IsNullOrWhiteSpace(configuration.HealthEndpointPath) ? "/health" : configuration.HealthEndpointPath;

        endpoints.MapGet(healthEndpointPath, () => Results.Ok(new { status = "Healthy" }));
    }
}
