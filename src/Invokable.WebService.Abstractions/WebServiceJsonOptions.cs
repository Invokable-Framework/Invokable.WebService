using System.Text.Json;
using System.Text.Json.Serialization;

namespace Invokable.WebService.Abstractions;

/// <summary>Provides the shared JSON serializer settings of Invokable.WebService.</summary>
/// <remarks>All JSON responses of the web service use the same naming policy and converter set, so the REST API, the dashboard, and custom endpoints serialize consistently. The shared options must not be modified.</remarks>
public static class WebServiceJsonOptions
{
    /// <summary>Gets the shared JSON serializer options: camelCase property names and enum values as strings.</summary>
    public static JsonSerializerOptions SerializerOptions { get; } = CreateSerializerOptions();

    /// <summary>Applies the shared settings to an existing serializer options instance.</summary>
    /// <param name="options">The serializer options instance to align with the shared settings.</param>
    /// <remarks>Framework-owned instances such as the MVC JSON options cannot be replaced; use this method to align them with the shared settings.</remarks>
    public static void ApplyTo(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.PropertyNameCaseInsensitive = true;
        options.Converters.Add(new JsonStringEnumConverter());
    }

    private static JsonSerializerOptions CreateSerializerOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        ApplyTo(options);

        return options;
    }
}
