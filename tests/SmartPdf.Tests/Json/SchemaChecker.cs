using System.Text.Json;
using System.Text.RegularExpressions;

namespace SmartPdf.Tests.Json;

/// <summary>Validates an instance against the JSON Schema keywords that the SmartPdf schema uses.</summary>
internal static class SchemaChecker
{
    internal static void Check(JsonElement root, JsonElement schema, JsonElement value, string path, List<string> errors)
    {
        foreach (var keyword in schema.EnumerateObject())
        {
            var rule = keyword.Value;
            switch (keyword.Name)
            {
                case "$ref":
                    var name = rule.GetString()!["#/$defs/".Length..];
                    Check(root, root.GetProperty("$defs").GetProperty(name), value, path, errors);
                    break;
                case "anyOf":
                    if (!rule.EnumerateArray().Any(option => Matches(root, option, value)))
                    {
                        errors.Add($"{path}: matches no anyOf option");
                    }

                    break;
                case "oneOf":
                    if (rule.EnumerateArray().Count(option => Matches(root, option, value)) != 1)
                    {
                        errors.Add($"{path}: does not match exactly one oneOf option");
                    }

                    break;
                case "type" when !HasType(value, rule.GetString()!):
                    errors.Add($"{path}: expected {rule.GetString()}, got {value.ValueKind}");
                    break;
                case "const" when !JsonElement.DeepEquals(rule, value):
                    errors.Add($"{path}: expected constant {rule}");
                    break;
                case "enum" when !rule.EnumerateArray().Any(option => JsonElement.DeepEquals(option, value)):
                    errors.Add($"{path}: {value} is not in the enum");
                    break;
                case "pattern" when value.ValueKind == JsonValueKind.String && !Regex.IsMatch(value.GetString()!, rule.GetString()!):
                    errors.Add($"{path}: {value} does not match the pattern");
                    break;
                case "minimum" when value.ValueKind == JsonValueKind.Number && value.GetDouble() < rule.GetDouble():
                case "maximum" when value.ValueKind == JsonValueKind.Number && value.GetDouble() > rule.GetDouble():
                    errors.Add($"{path}: {value} is out of range");
                    break;
                case "required" when value.ValueKind == JsonValueKind.Object:
                    errors.AddRange(rule.EnumerateArray()
                        .Where(required => !value.TryGetProperty(required.GetString()!, out _))
                        .Select(required => $"{path}: missing {required}"));
                    break;
                case "items" when value.ValueKind == JsonValueKind.Array:
                    foreach (var (item, index) in value.EnumerateArray().Select(static (item, index) => (item, index)))
                    {
                        Check(root, rule, item, $"{path}/{index}", errors);
                    }

                    break;
                case "additionalProperties" when value.ValueKind == JsonValueKind.Object:
                    var known = schema.TryGetProperty("properties", out var properties);
                    foreach (var property in value.EnumerateObject())
                    {
                        if (known && properties.TryGetProperty(property.Name, out _))
                        {
                            continue;
                        }

                        if (rule.ValueKind == JsonValueKind.False)
                        {
                            errors.Add($"{path}: unknown property {property.Name}");
                        }
                        else
                        {
                            Check(root, rule, property.Value, $"{path}/{property.Name}", errors);
                        }
                    }

                    break;
                case "properties" when value.ValueKind == JsonValueKind.Object:
                    foreach (var property in value.EnumerateObject())
                    {
                        if (rule.TryGetProperty(property.Name, out var propertySchema))
                        {
                            Check(root, propertySchema, property.Value, $"{path}/{property.Name}", errors);
                        }
                    }

                    break;
            }
        }
    }

    private static bool Matches(JsonElement root, JsonElement schema, JsonElement value)
    {
        var errors = new List<string>();
        Check(root, schema, value, "", errors);
        return errors.Count == 0;
    }

    private static bool HasType(JsonElement value, string type) => type switch
    {
        "object" => value.ValueKind == JsonValueKind.Object,
        "array" => value.ValueKind == JsonValueKind.Array,
        "string" => value.ValueKind == JsonValueKind.String,
        "number" => value.ValueKind == JsonValueKind.Number,
        "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
        "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        _ => false,
    };
}
