using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Invokable.WebService.Abstractions.Hosting;

/// <summary>Composes the request pipeline of the web service over the application's service provider.</summary>
/// <remarks>The pipeline does not create a separate container; every component resolves services from the host application.</remarks>
internal sealed class WebServicePipelineBuilder : IApplicationBuilder
{
    private readonly List<Func<RequestDelegate, RequestDelegate>> components = new List<Func<RequestDelegate, RequestDelegate>>();

    /// <summary>Creates a pipeline builder over the application service provider.</summary>
    /// <param name="applicationServices">The application service provider shared with the host application.</param>
    public WebServicePipelineBuilder(IServiceProvider applicationServices)
    {
        ApplicationServices = applicationServices ?? throw new ArgumentNullException(nameof(applicationServices));
    }

    /// <inheritdoc />
    public IServiceProvider ApplicationServices { get; set; }

    /// <inheritdoc />
    public IFeatureCollection ServerFeatures => ApplicationServices.GetRequiredService<IServer>().Features;

    /// <inheritdoc />
    public IDictionary<string, object?> Properties { get; } = new Dictionary<string, object?>();

    /// <inheritdoc />
    public IApplicationBuilder Use(Func<RequestDelegate, RequestDelegate> middleware)
    {
        ArgumentNullException.ThrowIfNull(middleware);

        components.Add(middleware);

        return this;
    }

    /// <inheritdoc />
    public IApplicationBuilder New()
    {
        return new WebServicePipelineBuilder(ApplicationServices);
    }

    /// <summary>Composes the registered components into the request pipeline.</summary>
    /// <returns>The request pipeline; requests without a matching endpoint receive the status code 404.</returns>
    public RequestDelegate Build()
    {
        RequestDelegate application = static context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        };

        for (var index = components.Count - 1; index >= 0; index--)
        {
            application = components[index](application);
        }

        return application;
    }
}
