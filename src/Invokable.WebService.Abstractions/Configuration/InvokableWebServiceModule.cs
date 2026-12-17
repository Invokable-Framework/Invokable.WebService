using Invokable.Configuration;
using Invokable.Module;
using Invokable.WebService.Abstractions.Hosting;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.Net;

namespace Invokable.WebService.Abstractions.Configuration;

/// <summary>Registers a Kestrel web server inside the application's generic host as an Invokable module.</summary>
public sealed class InvokableWebServiceModule : IInvokableModule
{
    /// <summary>Gets the module name.</summary>
    public string Name => "Invokable.WebService";

    /// <summary>Gets or sets the TCP port the web server listens on.</summary>
    public int Port { get; set; }

    /// <summary>Gets or sets the callback that configures the web service features.</summary>
    public Action<InvokableWebServiceConfigurationBuilder>? ConfigureWebService { get; set; }

    /// <summary>Registers the web service services in the application service collection.</summary>
    /// <param name="services">The application service collection.</param>
    public void ConfigureServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var webService = new InvokableWebServiceConfigurationBuilder
        {
            Port = Port
        };

        ConfigureWebService?.Invoke(webService);

        // Middleware services of the request pipeline; TryAdd keeps registrations of an existing web host of the application.
        services.AddOptions();
        services.AddLogging();
        services.AddRouting();
        services.TryAddSingleton(new DiagnosticListener("Invokable.WebService"));
        services.TryAddSingleton<DiagnosticSource>(serviceProvider => serviceProvider.GetRequiredService<DiagnosticListener>());

        // Kestrel as the web server, bound to the configured port.
        services.Configure<KestrelServerOptions>(options => ConfigureListener(options, webService));
        services.TryAddSingleton<IConnectionListenerFactory, SocketTransportFactory>();
        services.TryAddSingleton<IServer, KestrelServer>();

        // The hosted service owns the request pipeline and the server lifetime.
        services.TryAddSingleton(webService);
        services.TryAddSingleton<WebServiceHostedService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, WebServiceHostedService>(serviceProvider => serviceProvider.GetRequiredService<WebServiceHostedService>()));

        // Features contribute their services after the base registrations.
        webService.ApplyServices(services);
    }

    /// <summary>Applies the Invokable registrations of the module.</summary>
    /// <param name="builder">The Invokable builder.</param>
    public void Configure(IInvokableConfigurationBuilder builder)
    {
        // The web service does not register jobs or execution components.
    }

    private static void ConfigureListener(KestrelServerOptions options, InvokableWebServiceConfigurationBuilder webService)
    {
        if (webService.BindAddress == IPAddress.Any || webService.BindAddress == IPAddress.IPv6Any)
        {
            options.ListenAnyIP(webService.Port);
        }
        else
        {
            options.Listen(webService.BindAddress, webService.Port);
        }
    }
}
