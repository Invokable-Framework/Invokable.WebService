using Invokable.Configuration;
using Invokable.WebService.Abstractions.Configuration;
using Invokable.WebService.Abstractions.Extensions;
using Invokable.WebService.Abstractions.Hosting;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Diagnostics;
using System.Linq;

namespace Invokable.WebService.Abstractions.Test.Extensions;

public class AddWebServiceTests
{
    [Test]
    public void AddWebService_registers_the_required_services()
    {
        var services = new ServiceCollection();
        var builder = new InvokableConfigurationBuilder(services);

        builder.AddWebService(8080);

        Assert.That(services.Any(service => service.ServiceType == typeof(IServer) && service.ImplementationType == typeof(KestrelServer)), Is.True);
        Assert.That(services.Any(service => service.ServiceType == typeof(IConnectionListenerFactory) && service.ImplementationType == typeof(SocketTransportFactory)), Is.True);
        Assert.That(services.Any(service => service.ServiceType == typeof(InvokableWebServiceConfigurationBuilder)), Is.True);
        Assert.That(services.Any(service => service.ServiceType == typeof(WebServiceHostedService)), Is.True);
        Assert.That(services.Any(service => service.ServiceType == typeof(IHostedService) && service.ImplementationFactory != null), Is.True);
        Assert.That(services.Any(service => service.ServiceType == typeof(DiagnosticListener)), Is.True);
    }

    [Test]
    public void AddWebService_passes_the_web_service_builder_to_configure()
    {
        InvokableWebServiceConfigurationBuilder? receivedBuilder = null;
        var services = new ServiceCollection();
        var builder = new InvokableConfigurationBuilder(services);

        builder.AddWebService(8080, webService => receivedBuilder = webService);

        var registeredBuilder = (InvokableWebServiceConfigurationBuilder)services.Single(service => service.ServiceType == typeof(InvokableWebServiceConfigurationBuilder)).ImplementationInstance!;

        Assert.That(receivedBuilder, Is.Not.Null);
        Assert.That(receivedBuilder!.Port, Is.EqualTo(8080));
        Assert.That(registeredBuilder, Is.SameAs(receivedBuilder));
    }

    [Test]
    public void AddWebService_returns_the_invokable_builder()
    {
        var services = new ServiceCollection();
        var builder = new InvokableConfigurationBuilder(services);

        var result = builder.AddWebService(8080);

        Assert.That(result, Is.SameAs(builder));
    }
}
