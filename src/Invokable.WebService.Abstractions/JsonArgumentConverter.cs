using System.Collections.Generic;
using System.Text.Json;

namespace Invokable.WebService.Abstractions;

/// <summary>Converts JSON argument values into CLR objects for job execution.</summary>
public static class JsonArgumentConverter
{
    /// <summary>Converts the supplied JSON elements into argument values keyed by parameter name.</summary>
    /// <param name="arguments">The JSON argument values, keyed by parameter name.</param>
    /// <returns>The converted arguments, or <see langword="null"/> when no arguments were supplied.</returns>
    public static IReadOnlyDictionary<string, object?>? ToArguments(IReadOnlyDictionary<string, JsonElement>? arguments)
    {
        if (arguments is null)
        {
            return null;
        }

        var converted = new Dictionary<string, object?>(arguments.Count);
        foreach (var argument in arguments)
        {
            converted.Add(argument.Key, ToObject(argument.Value));
        }

        return converted;
    }

    /// <summary>Converts a single JSON element into a CLR object.</summary>
    /// <param name="element">The JSON element to convert.</param>
    /// <returns>The converted value.</returns>
    public static object? ToObject(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => ToDictionary(element),
            JsonValueKind.Array => ToList(element),
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => ToNumber(element),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    private static Dictionary<string, object?> ToDictionary(JsonElement element)
    {
        var dictionary = new Dictionary<string, object?>();
        foreach (var property in element.EnumerateObject())
        {
            dictionary.Add(property.Name, ToObject(property.Value));
        }

        return dictionary;
    }

    private static List<object?> ToList(JsonElement element)
    {
        var list = new List<object?>();
        foreach (var item in element.EnumerateArray())
        {
            list.Add(ToObject(item));
        }

        return list;
    }

    private static object ToNumber(JsonElement element)
    {
        if (element.TryGetInt32(out var int32))
        {
            return int32;
        }

        if (element.TryGetInt64(out var int64))
        {
            return int64;
        }

        return element.GetDouble();
    }
}
