using Invokable.WebService.Abstractions.Authentication;
using Invokable.WebService.Abstractions.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;

namespace Invokable.WebService.Dashboard.Configuration;

/// <summary>Configures the dashboard of a web service; the authentication method decides how requests are authenticated.</summary>
public sealed class DashboardConfigurationBuilder
{
    private readonly InvokableWebServiceConfigurationBuilder configuration;
    private readonly List<string> authenticationSchemes = new List<string>();

    /// <summary>Creates the dashboard configuration builder.</summary>
    /// <param name="configuration">The web service configuration builder receiving the registrations.</param>
    /// <param name="options">The dashboard options the builder configures.</param>
    public DashboardConfigurationBuilder(InvokableWebServiceConfigurationBuilder configuration, DashboardOptions options)
    {
        this.configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        Options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>Gets the dashboard options; for example the path and the title of the dashboard.</summary>
    public DashboardOptions Options { get; }

    /// <summary>Gets a value indicating whether authentication was configured for the dashboard.</summary>
    public bool AuthenticationConfigured { get; private set; }

    /// <summary>Gets the authentication schemes collected through the Use methods; the authorization policy binds to them.</summary>
    public IReadOnlyList<string> AuthenticationSchemes => authenticationSchemes;

    /// <summary>Authenticates dashboard requests with Basic credentials validated through the configured credential validator.</summary>
    /// <param name="configure">An optional callback that configures the basic authentication.</param>
    /// <returns>The same builder, allowing additional registrations to be chained.</returns>
    public DashboardConfigurationBuilder UseBasicAuthentication(Action<BasicAuthenticationOptions>? configure = null)
    {
        var options = new BasicAuthenticationOptions();
        configure?.Invoke(options);

        authenticationSchemes.Add(WebServiceAuthenticationSchemes.Basic);

        RegisterAuthentication(services =>
        {
            services
                .AddAuthentication()
                .AddScheme<BasicAuthenticationOptions, BasicAuthenticationHandler>(WebServiceAuthenticationSchemes.Basic, authOptions =>
                {
                    authOptions.Realm = options.Realm;
                    authOptions.Validator = options.Validator;
                });
        });

        return this;
    }

    private void RegisterAuthentication(Action<IServiceCollection> configure)
    {
        if (AuthenticationConfigured)
        {
            configuration.AddServices(configure);
            return;
        }

        AuthenticationConfigured = true;
        configuration.AddServices(services =>
        {
            services.AddAuthorizationBuilder().AddPolicy(WebServicePolicies.Dashboard, policy => policy
                .AddAuthenticationSchemes(WebServiceAuthenticationSchemes.Basic)
                .RequireAuthenticatedUser());
            configure(services);
        });
        configuration.AddPipelineConfiguration(applicationBuilder =>
        {
            applicationBuilder.UseAuthentication();
            applicationBuilder.UseAuthorization();
        });
    }
}
