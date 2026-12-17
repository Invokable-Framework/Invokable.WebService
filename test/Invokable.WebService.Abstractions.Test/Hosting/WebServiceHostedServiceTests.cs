using Invokable.Configuration;
using Invokable.WebService.Abstractions.Configuration;
using Invokable.WebService.Abstractions.Extensions;
using Invokable.WebService.Abstractions.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Invokable.WebService.Abstractions.Test.Hosting;

public class WebServiceHostedServiceTests
{
    [Test]
    public async Task StartAsync_responds_to_the_health_endpoint()
    {
        var port = GetFreePort();
        await using var provider = CreateProvider(port);
        var hostedService = provider.GetRequiredService<WebServiceHostedService>();

        await hostedService.StartAsync(CancellationToken.None);
        try
        {
            using var httpClient = new HttpClient();
            var response = await httpClient.GetAsync($"http://localhost:{port}/health");
            var content = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(content, Does.Contain("\"status\":\"Healthy\""));
        }
        finally
        {
            await hostedService.StopAsync(CancellationToken.None);
        }
    }

    [Test]
    public async Task StartAsync_applies_the_endpoint_mappings_of_features()
    {
        var port = GetFreePort();
        await using var provider = CreateProvider(port, webService => webService.MapEndpoints(endpoints => endpoints.MapGet("/ping", () => Results.Text("pong"))));
        var hostedService = provider.GetRequiredService<WebServiceHostedService>();

        await hostedService.StartAsync(CancellationToken.None);
        try
        {
            using var httpClient = new HttpClient();
            var content = await httpClient.GetStringAsync($"http://localhost:{port}/ping");

            Assert.That(content, Is.EqualTo("pong"));
        }
        finally
        {
            await hostedService.StopAsync(CancellationToken.None);
        }
    }

    [Test]
    public async Task StopAsync_releases_the_port()
    {
        var port = GetFreePort();
        await using var provider = CreateProvider(port);
        var hostedService = provider.GetRequiredService<WebServiceHostedService>();

        await hostedService.StartAsync(CancellationToken.None);
        await hostedService.StopAsync(CancellationToken.None);

        Assert.DoesNotThrow(() =>
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
        });
    }

    [Test]
    public async Task GenericHost_starts_and_stops_the_web_service()
    {
        var port = GetFreePort();
        var hostBuilder = Host.CreateApplicationBuilder();
        new InvokableConfigurationBuilder(hostBuilder.Services).AddWebService(port);

        using var host = hostBuilder.Build();
        await host.StartAsync();
        try
        {
            using var httpClient = new HttpClient();
            var response = await httpClient.GetAsync($"http://localhost:{port}/health");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
        finally
        {
            await host.StopAsync();
        }
    }

    private static ServiceProvider CreateProvider(int port, Action<InvokableWebServiceConfigurationBuilder>? configure = null)
    {
        var services = new ServiceCollection();
        new InvokableConfigurationBuilder(services).AddWebService(port, configure);

        return services.BuildServiceProvider();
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
}
