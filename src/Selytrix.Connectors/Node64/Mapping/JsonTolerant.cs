using System.Text.Json;

namespace Selytrix.Connectors.Node64.Mapping;

/// <summary>
/// Tolerant extraction helpers for Node64 JSON responses. Node64 versions differ in
/// available fields; everything unknown stays null instead of failing the sync.
/// No invented endpoints or field names: candidates are taken from the official
/// documentation and cross-checked against the node's OpenAPI description at connect time.
/// </summary>
public static class JsonTolerant
{
    public static string? Str(JsonElement e, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v))
            {
                if (v.ValueKind == JsonValueKind.String) return v.GetString();
                if (v.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False) return v.GetRawText();
            }
        }
        return null;
    }

    public static double? Num(JsonElement e, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v))
            {
                switch (v.ValueKind)
                {
                    case JsonValueKind.Number when v.TryGetDouble(out var d):
                        return d;
                    case JsonValueKind.String when double.TryParse(v.GetString(), System.Globalization.CultureInfo.InvariantCulture, out var d):
                        return d;
                }
            }
        }
        return null;
    }

    public static bool? Bool(JsonElement e, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v))
            {
                if (v.ValueKind == JsonValueKind.True) return true;
                if (v.ValueKind == JsonValueKind.False) return false;
                if (v.ValueKind == JsonValueKind.String && bool.TryParse(v.GetString(), out var b)) return b;
            }
        }
        return null;
    }

    public static DateTimeOffset? Time(JsonElement e, params string[] keys)
    {
        var raw = Str(e, keys);
        if (raw is null) return null;
        if (DateTimeOffset.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var t))
        {
            return t;
        }
        // Unix epoch seconds / milliseconds.
        if (double.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture, out var unix))
        {
            return unix > 1e12 ? DateTimeOffset.FromUnixTimeMilliseconds((long)unix) : DateTimeOffset.FromUnixTimeSeconds((long)unix);
        }
        return null;
    }

    public static JsonElement? Obj(JsonElement e, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Object)
            {
                return v.Clone();
            }
        }
        return null;
    }

    public static IEnumerable<JsonElement> Arr(JsonElement e, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in v.EnumerateArray())
                {
                    yield return item;
                }
                yield break;
            }
        }
    }

    public static IReadOnlyList<string> StrList(JsonElement e, params string[] keys)
    {
        var result = new List<string>();
        foreach (var item in Arr(e, keys))
        {
            if (item.ValueKind == JsonValueKind.String) result.Add(item.GetString()!);
        }
        return result;
    }

    /// <summary>Returns the data array of a response, unwrapping common envelopes ({data:[…]}, {items:[…]}).</summary>
    public static IEnumerable<JsonElement> Items(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray()) yield return item;
            yield break;
        }
        if (root.ValueKind != JsonValueKind.Object) yield break;
        foreach (var key in new[] { "data", "items", "checks", "hosts", "events", "incidents", "maintenance", "problems", "series", "results" })
        {
            if (root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in v.EnumerateArray()) yield return item;
                yield break;
            }
        }
        // Single object responses are returned as-is so callers can inspect fields directly.
        yield return root;
    }

    public static string Raw(JsonElement e) => e.GetRawText();
}
