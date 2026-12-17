using Invokable.WebService.Abstractions.Authentication;
using Invokable.WebService.Abstractions.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;

namespace Invokable.WebService.RestAPI.Configuration;

/// <summary>Configures the REST API of a web service; the authentication methods decide how requests are authenticated.</summary>
public sealed class RestApiConfigurationBuilder
{
    private readonly InvokableWebServiceConfigurationBuilder configuration;
    private readonly List<string> authenticationSchemes = new List<string>();

    /// <summary>Creates the REST API configuration builder.</summary>
    /// <param name="configuration">The web service configuration builder receiving the registrations.</param>
    public RestApiConfigurationBuilder(InvokableWebServiceConfigurationBuilder configuration)
    {
        this.configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    }

    /// <summary>Gets a value indicating whether authentication was configured for the REST API.</summary>
    public bool AuthenticationConfigured { get; private set; }

    /// <summary>Gets the authentication schemes collected through the Use methods; the authorization policy binds to them.</summary>
    public IReadOnlyList<string> AuthenticationSchemes => authenticationSchemes;

    /// <summary>Authenticates requests with an API key header. Can be combined with <see cref="UseJwt"/>.</summary>
    /// <param name="configure">An optional callback that configures the API key authentication.</param>
    /// <returns>The same builder, allowing additional registrations to be chained.</returns>
    public RestApiConfigurationBuilder UseApiKey(Action<ApiKeyOptions>? configure = null)
    {
        var options = new ApiKeyOptions();
        configure?.Invoke(options);

        authenticationSchemes.Add(WebServiceAuthenticationSchemes.ApiKey);

        RegisterAuthentication(services =>
        {
            services
                .AddAuthentication()
                .AddScheme<ApiKeyOptions, ApiKeyAuthenticationHandler>(WebServiceAuthenticationSchemes.ApiKey, authOptions =>
                {
                    authOptions.HeaderName = options.HeaderName;
                    foreach (var key in options.Keys)
                    {
                        authOptions.Keys.Add(key);
                    }
                });
        });

        return this;
    }

    /// <summary>Authenticates requests with a bearer token validated through the configured token validator. Can be combined with <see cref="UseApiKey"/>.</summary>
    /// <param name="configure">An optional callback that configures the bearer token authentication.</param>
    /// <returns>The same builder, allowing additional registrations to be chained.</returns>
    public RestApiConfigurationBuilder UseJwt(Action<JwtOptions>? configure = null)
    {
        var options = new JwtOptions();
        configure?.Invoke(options);

        authenticationSchemes.Add(WebServiceAuthenticationSchemes.Jwt);

        RegisterAuthentication(services =>
        {
            services
                .AddAuthentication()
                .AddScheme<JwtOptions, JwtAuthenticationHandler>(WebServiceAuthenticationSchemes.Jwt, authOptions =>
                {
                    authOptions.TokenValidator = options.TokenValidator;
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
        configuration.AddServices(configure);
        configuration.AddPipelineConfiguration(applicationBuilder =>
        {
            applicationBuilder.UseAuthentication();
            applicationBuilder.UseAuthorization();
        });
    }
}
