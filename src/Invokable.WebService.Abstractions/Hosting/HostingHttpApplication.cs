using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using System;
using System.Threading.Tasks;

namespace Invokable.WebService.Abstractions.Hosting;

/// <summary>Connects the composed request pipeline to the web server.</summary>
internal sealed class HostingHttpApplication : IHttpApplication<DefaultHttpContext>
{
    private readonly RequestDelegate pipeline;

    /// <summary>Creates the HTTP application.</summary>
    /// <param name="pipeline">The composed request pipeline.</param>
    public HostingHttpApplication(RequestDelegate pipeline)
    {
        this.pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
    }

    /// <inheritdoc />
    public DefaultHttpContext CreateContext(IFeatureCollection contextFeatures)
    {
        return new DefaultHttpContext(contextFeatures);
    }

    /// <inheritdoc />
    public Task ProcessRequestAsync(DefaultHttpContext context)
    {
        return pipeline(context);
    }

    /// <inheritdoc />
    public void DisposeContext(DefaultHttpContext context, Exception? exception)
    {
        // The web server owns the feature lifetime; request scopes are managed by the pipeline.
    }
}
