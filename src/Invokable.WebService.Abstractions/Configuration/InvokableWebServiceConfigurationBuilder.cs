using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Net;

namespace Invokable.WebService.Abstractions.Configuration;

/// <summary>Collects the configuration of a web service hosted inside the application's generic host.</summary>
/// <remarks>Features such as the REST API and the dashboard contribute services and endpoints to this builder. The web server itself is started by Invokable.WebService.</remarks>
public class InvokableWebServiceConfigurationBuilder
{
    private readonly List<Action<IServiceCollection>> serviceConfigurations = new List<Action<IServiceCollection>>();
    private readonly List<Action<IEndpointRouteBuilder>> endpointMappings = new List<Action<IEndpointRouteBuilder>>();
    private readonly List<Action<IApplicationBuilder>> pipelineConfigurations = new List<Action<IApplicationBuilder>>();
    private readonly HashSet<string> appliedFeatures = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Gets or sets the TCP port the web server listens on.</summary>
    public int Port { get; set; }

    /// <summary>Gets or sets the IP address the web server binds to; the default binds to all network interfaces.</summary>
    public IPAddress BindAddress { get; set; } = IPAddress.Any;

    /// <summary>Gets or sets the path of the health endpoint; the default is "/health".</summary>
    public string HealthEndpointPath { get; set; } = "/health";

    /// <summary>Gets or sets a value indicating whether the authentication middleware was added to the pipeline; set by the feature configuration levels.</summary>
    public bool AuthenticationMiddlewareAdded { get; set; }

    /// <summary>Registers a pipeline contribution applied after routing and before the endpoints; features use it to add authentication middleware.</summary>
    /// <param name="configure">A callback that composes middleware into the request pipeline.</param>
    /// <returns>The same builder, allowing additional registrations to be chained.</returns>
    public InvokableWebServiceConfigurationBuilder AddPipelineConfiguration(Action<IApplicationBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        pipelineConfigurations.Add(configure);

        return this;
    }

    /// <summary>Registers services required by a web service feature.</summary>
    /// <param name="configure">A callback that registers the services of the feature in the application service collection.</param>
    /// <returns>The same builder, allowing additional registrations to be chained.</returns>
    public InvokableWebServiceConfigurationBuilder AddServices(Action<IServiceCollection> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        serviceConfigurations.Add(configure);

        return this;
    }

    /// <summary>Registers an endpoint mapping contributed by a web service feature.</summary>
    /// <param name="map">A callback that maps the endpoints of the feature in the endpoint route builder.</param>
    /// <returns>The same builder, allowing additional registrations to be chained.</returns>
    public InvokableWebServiceConfigurationBuilder MapEndpoints(Action<IEndpointRouteBuilder> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        endpointMappings.Add(map);

        return this;
    }

    /// <summary>Marks a web service feature as applied.</summary>
    /// <param name="name">The unique name of the feature, for example "Invokable.WebService.RestAPI".</param>
    /// <returns><see langword="true"/> when the feature was not applied before and is now marked; <see langword="false"/> when the feature was already applied.</returns>
    /// <remarks>Feature packages call this method before registering their services and endpoints, so repeated registration cannot create duplicate endpoints.</remarks>
    public bool TryAddFeature(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("The feature name must not be null or whitespace.", nameof(name));
        }

        return appliedFeatures.Add(name);
    }

    /// <summary>Applies the collected service registrations to the application service collection.</summary>
    /// <param name="services">The application service collection.</param>
    internal void ApplyServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        foreach (var configure in serviceConfigurations)
        {
            configure(services);
        }
    }

    /// <summary>Applies the collected endpoint mappings to the endpoint route builder.</summary>
    /// <param name="endpoints">The endpoint route builder of the web service pipeline.</param>
    internal void ApplyEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        foreach (var map in endpointMappings)
        {
            map(endpoints);
        }
    }

    /// <summary>Applies the collected pipeline contributions to the request pipeline.</summary>
    /// <param name="applicationBuilder">The request pipeline of the web service.</param>
    internal void ApplyPipelineConfigurations(IApplicationBuilder applicationBuilder)
    {
        ArgumentNullException.ThrowIfNull(applicationBuilder);

        foreach (var configure in pipelineConfigurations)
        {
            configure(applicationBuilder);
        }
    }

    /// <summary>Gets the number of registered pipeline contributions; for diagnostics.</summary>
    internal int PipelineConfigurationCount => pipelineConfigurations.Count;
}
