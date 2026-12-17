using Invokable.Configuration;
using Invokable.WebService.Abstractions.Configuration;
using System;

namespace Invokable.WebService.Abstractions.Extensions;

/// <summary>Registers web services on an <see cref="IInvokableConfigurationBuilder"/>.</summary>
public static class InvokableConfigurationBuilderExtensions
{
    /// <summary>Registers a Kestrel web server inside the application's generic host.</summary>
    /// <param name="builder">The Invokable configuration builder receiving the web service registrations.</param>
    /// <param name="port">The TCP port the web server listens on.</param>
    /// <param name="configure">An optional callback that configures the web service, for example by adding the REST API or the dashboard.</param>
    /// <returns>The same builder, allowing additional registrations to be chained.</returns>
    /// <remarks>The web service is registered as an Invokable module and shares the service provider of the host application. Call this method once per application.</remarks>
    public static IInvokableConfigurationBuilder AddWebService(this IInvokableConfigurationBuilder builder, int port, Action<InvokableWebServiceConfigurationBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.AddInvokableModule<InvokableWebServiceModule>(module =>
        {
            module.Port = port;
            module.ConfigureWebService = configure;
        });
    }
}
