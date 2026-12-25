using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>
/// Builds the JSON Schema from the serializer contract, so names, required properties and node types follow the model.
/// Types with a custom converter are described here by hand.
/// </summary>
internal sealed class JsonSchemaGenerator(JsonSerializerOptions options)
{
    private readonly SortedDictionary<string, JsonNode> _definitions = new(StringComparer.Ordinal);

    internal string Generate(Type rootType)
    {
        var root = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["title"] = "SmartPdf document",
        };

        foreach (var (name, value) in ObjectSchema(options.GetTypeInfo(rootType), discriminator: null))
        {
            root[name] = value?.DeepClone();
        }

        var definitions = new JsonObject();
        foreach (var (name, schema) in _definitions)
        {
            definitions[name] = schema;
        }

        root["$defs"] = definitions;

        var buffer = new ArrayBufferWriter<byte>();
        var writerOptions = new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using (var writer = new Utf8JsonWriter(buffer, writerOptions))
        {
            root.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan) + "\n";
    }

    private JsonObject SchemaFor(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (type == typeof(string))
        {
            return Primitive("string");
        }

        if (type == typeof(bool))
        {
            return Primitive("boolean");
        }

        if (type == typeof(int))
        {
            return Primitive("integer");
        }

        if (type == typeof(double))
        {
            return Primitive("number");
        }

        if (type == typeof(DateTimeOffset))
        {
            return new JsonObject { ["type"] = "string", ["format"] = "date-time" };
        }

        if (type == typeof(ReadOnlyMemory<byte>))
        {
            return new JsonObject { ["type"] = "string", ["contentEncoding"] = "base64" };
        }

        if (type == typeof(Length))
        {
            return Define(type.Name, LengthSchema);
        }

        if (type == typeof(Color))
        {
            return Define(type.Name, static () => new JsonObject { ["type"] = "string", ["pattern"] = "^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$" });
        }

        if (type == typeof(Edges))
        {
            return Define(type.Name, EdgesSchema);
        }

        if (type == typeof(PageSize))
        {
            return Define(type.Name, PageSizeSchema);
        }

        if (type == typeof(AltText))
        {
            return Define(type.Name, AltTextSchema);
        }

        if (type == typeof(TableTrack))
        {
            return Define(type.Name, TableTrackSchema);
        }

        if (type == typeof(AttachmentRelationship))
        {
            return Define(type.Name, static () => Enumeration(Enum.GetNames<AttachmentRelationship>()));
        }

        if (type == typeof(TextAlign))
        {
            return Define(type.Name, static () => Enumeration(Enum.GetNames<TextAlign>()));
        }

        if (type == typeof(FontWeight))
        {
            return Define(type.Name, static () => Enumeration(Enum.GetNames<FontWeight>()));
        }

        if (type == typeof(FontStyle))
        {
            return Define(type.Name, static () => Enumeration(Enum.GetNames<FontStyle>()));
        }

        if (type == typeof(VerticalAlign))
        {
            return Define(type.Name, static () => Enumeration(Enum.GetNames<VerticalAlign>()));
        }

        if (type == typeof(Anchor))
        {
            return Define(type.Name, static () => Enumeration(Enum.GetNames<Anchor>()));
        }

        if (type == typeof(FacturXConformanceLevel))
        {
            return Define(type.Name, static () => Enumeration(Enum.GetNames<FacturXConformanceLevel>()));
        }

        if (type == typeof(ConformanceProfile))
        {
            return Define(type.Name, static () => Enumeration(ConformanceProfileJsonConverter.Names));
        }

        var info = options.GetTypeInfo(type);
        return info.Kind switch
        {
            JsonTypeInfoKind.Enumerable => new JsonObject { ["type"] = "array", ["items"] = ItemSchema(info.ElementType!) },
            JsonTypeInfoKind.Dictionary => new JsonObject { ["type"] = "object", ["additionalProperties"] = SchemaFor(info.ElementType!) },
            JsonTypeInfoKind.Object when info.PolymorphismOptions is { } polymorphism => Define(type.Name, () => UnionSchema(polymorphism)),
            JsonTypeInfoKind.Object => Define(type.Name, () => ObjectSchema(info, discriminator: null)),
            _ => throw new InvalidOperationException($"No JSON Schema mapping for {type}."),
        };
    }

    // Inlines and cells may be plain strings.
    private JsonObject ItemSchema(Type type) => type == typeof(InlineNode) || type == typeof(TableCell)
        ? new JsonObject { ["anyOf"] = new JsonArray(Primitive("string"), SchemaFor(type)) }
        : SchemaFor(type);

    private JsonObject Define(string name, Func<JsonObject> create)
    {
        if (!_definitions.ContainsKey(name))
        {
            // Reserve the name first: node types refer to each other.
            _definitions.Add(name, new JsonObject());
            _definitions[name] = create();
        }

        return new JsonObject { ["$ref"] = "#/$defs/" + name };
    }

    private JsonObject UnionSchema(JsonPolymorphismOptions polymorphism)
    {
        var variants = new JsonArray();
        foreach (var derived in polymorphism.DerivedTypes)
        {
            var info = options.GetTypeInfo(derived.DerivedType);
            variants.Add((JsonNode)Define(derived.DerivedType.Name, () => ObjectSchema(info, (string)derived.TypeDiscriminator!)));
        }

        return new JsonObject { ["anyOf"] = variants };
    }

    private JsonObject ObjectSchema(JsonTypeInfo info, string? discriminator)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        if (discriminator is not null)
        {
            properties["type"] = new JsonObject { ["const"] = discriminator };
            required.Add((JsonNode)"type");
        }

        var content = ShorthandText.ContentOf(info.Type);
        foreach (var property in info.Properties)
        {
            var propertySchema = info.Type == typeof(Table) && property.Name == ShorthandStrings.Caption
                ? Define("Caption", CaptionSchema)
                : SchemaFor(property.PropertyType);
            if (info.Type == typeof(Heading) && property.Name == "level")
            {
                propertySchema["minimum"] = 1;
                propertySchema["maximum"] = 6;
            }

            if (info.Type == typeof(Paragraph) && property.Name == "maxLines")
            {
                propertySchema["minimum"] = 1;
            }

            properties[property.Name] = propertySchema;
            if (property.Name != content
                && (property.IsRequired || property.AssociatedParameter is { IsMemberInitializer: false, HasDefaultValue: false }))
            {
                required.Add((JsonNode)property.Name);
            }
        }

        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties };
        if (required.Count > 0)
        {
            schema["required"] = required;
        }

        if (content is not null)
        {
            schema["oneOf"] = new JsonArray(Require(content), Require(ShorthandText.Name));
        }

        // A link leads to one target.
        if (info.Type == typeof(Link))
        {
            schema["oneOf"] = new JsonArray(Require("uri"), Require("targetId"));
        }

        schema["additionalProperties"] = false;
        return schema;

        static JsonObject Require(string name) => new() { ["required"] = new JsonArray((JsonNode)name) };
    }

    // A paragraph that needs no "type", or its text. The paragraph among the blocks needs one.
    private JsonObject CaptionSchema() => new()
    {
        ["anyOf"] = new JsonArray(Primitive("string"), ObjectSchema(options.GetTypeInfo(typeof(Paragraph)), discriminator: null)),
    };

    private JsonObject TableTrackSchema()
    {
        var width = Define("TableWidth", static () => new JsonObject
        {
            ["anyOf"] = new JsonArray(
                Primitive("number"),
                new JsonObject { ["type"] = "string", ["pattern"] = "^(auto|[0-9]+(\\.[0-9]+)?fr|" + Length.Pattern + ")$" }),
        });
        var properties = new JsonObject { ["width"] = width.DeepClone(), ["align"] = SchemaFor(typeof(TextAlign)) };
        var aligned = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray((JsonNode)"width"),
            ["additionalProperties"] = false,
        };
        return new JsonObject { ["anyOf"] = new JsonArray(width, aligned) };
    }

    private static JsonObject Primitive(string type) => new() { ["type"] = type };

    private static JsonObject Enumeration(IEnumerable<string> names) =>
        new() { ["type"] = "string", ["enum"] = new JsonArray([.. names.Select(static n => (JsonNode?)n)]) };

    private static JsonObject LengthSchema() => new()
    {
        ["anyOf"] = new JsonArray(
            Primitive("number"),
            new JsonObject { ["type"] = "string", ["pattern"] = "^" + Length.Pattern + "$" }),
    };

    private JsonObject EdgesSchema() => new()
    {
        ["anyOf"] = new JsonArray(SchemaFor(typeof(Length)), LengthObjectSchema(required: false, "top", "right", "bottom", "left")),
    };

    private JsonObject PageSizeSchema() => new()
    {
        ["anyOf"] = new JsonArray(
            Enumeration(PageSizeJsonConverter.Named.Select(static n => n.Name)),
            LengthObjectSchema(required: true, "width", "height")),
    };

    private static JsonObject AltTextSchema() => new()
    {
        ["anyOf"] = new JsonArray(
            Primitive("string"),
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject { ["decorative"] = new JsonObject { ["const"] = true } },
                ["required"] = new JsonArray((JsonNode)"decorative"),
                ["additionalProperties"] = false,
            }),
    };

    private JsonObject LengthObjectSchema(bool required, params string[] names)
    {
        var properties = new JsonObject();
        foreach (var name in names)
        {
            properties[name] = SchemaFor(typeof(Length));
        }

        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties };
        if (required)
        {
            schema["required"] = new JsonArray([.. names.Select(static n => (JsonNode?)n)]);
        }

        schema["additionalProperties"] = false;
        return schema;
    }
}
