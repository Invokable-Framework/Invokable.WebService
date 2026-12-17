using Invokable.WebService.Abstractions;
using Invokable.WebService.Abstractions.Authentication;
using Invokable.WebService.Abstractions.Configuration;
using Invokable.WebService.RestAPI.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace Invokable.WebService.RestAPI.Extensions;

/// <summary>Adds the REST API to a web service.</summary>
public static class WebServiceConfigurationBuilderRestApiExtensions
{
    /// <summary>Adds the REST API of Invokable.WebService to the web service.</summary>
    /// <param name="builder">The web service configuration builder receiving the REST API.</param>
    /// <param name="configure">An optional callback that configures the REST API, for example the authentication of its endpoints.</param>
    /// <returns>The same builder, allowing additional registrations to be chained.</returns>
    public static InvokableWebServiceConfigurationBuilder AddRestAPI(this InvokableWebServiceConfigurationBuilder builder, Action<RestApiConfigurationBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.TryAddFeature("Invokable.WebService.RestAPI"))
        {
            return builder;
        }

        var restApi = new RestApiConfigurationBuilder(builder);
        configure?.Invoke(restApi);

        builder.AddServices(services =>
        {
            services
                .AddControllers()
                .AddApplicationPart(typeof(WebServiceConfigurationBuilderRestApiExtensions).Assembly)
                .AddJsonOptions(options => WebServiceJsonOptions.ApplyTo(options.JsonSerializerOptions));
        });

        if (restApi.AuthenticationConfigured)
        {
            builder.AddServices(services => services.AddAuthorization(options =>
            {
                options.AddPolicy(WebServicePolicies.RestApi, policy => policy
                    .AddAuthenticationSchemes(restApi.AuthenticationSchemes.ToArray())
                    .RequireAuthenticatedUser());
            }));
        }

        builder.MapEndpoints(endpoints =>
        {
            var controllers = endpoints.MapControllers();

            if (restApi.AuthenticationConfigured)
            {
                controllers.RequireAuthorization(WebServicePolicies.RestApi);
            }
        });

        return builder;
    }
}
