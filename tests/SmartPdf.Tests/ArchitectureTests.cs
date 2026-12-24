using System.Reflection;
using SmartPdf.Core.Model;
using Xunit;

namespace SmartPdf.Tests;

public sealed class ArchitectureTests
{
    private static readonly Dictionary<string, int> LayerRank = new(StringComparer.Ordinal)
    {
        ["SmartPdf.Core.Diagnostics"] = 0,
        ["SmartPdf.Core.Cos"] = 0,
        ["SmartPdf.Core.Fonts"] = 0,
        ["SmartPdf.Core.Text"] = 1,
        ["SmartPdf.Core.Imaging"] = 0,
        ["SmartPdf.Core.Content"] = 2,
        ["SmartPdf.Core.Document"] = 3,
        ["SmartPdf.Core.Conformance"] = 4,
        ["SmartPdf.Core.Model"] = 5,
        ["SmartPdf.Core.Layout"] = 6,
        ["SmartPdf.Core.Json"] = 6,
    };

    private static readonly HashSet<string> PdfFreeLayers = new(StringComparer.Ordinal)
    {
        "SmartPdf.Core.Fonts",
        "SmartPdf.Core.Text",
        "SmartPdf.Core.Imaging",
    };

    [Fact]
    public void CoreAssembly_DependsOnlyOnBclAssemblies()
    {
        var assembly = typeof(Length).Assembly;
        var nonBclReferences = assembly
            .GetReferencedAssemblies()
            .Select(static name => name.Name)
            .Where(static name => name is not null
                && !name.StartsWith("System.", StringComparison.Ordinal)
                && !string.Equals(name, "System", StringComparison.Ordinal)
                && !string.Equals(name, "netstandard", StringComparison.Ordinal))
            .ToArray();

        Assert.Empty(nonBclReferences);
    }

    [Fact]
    public void CoreAssembly_DoesNotUseOsCryptography()
    {
        // Core must run on browser-wasm without depending on platform crypto.
        var references = typeof(Length).Assembly.GetReferencedAssemblies().Select(static name => name.Name);

        Assert.DoesNotContain("System.Security.Cryptography", references);
    }

    [Fact]
    public void CoreNamespaces_FollowDownwardOnlyLayering()
    {
        var assembly = typeof(Length).Assembly;
        var violations = new List<string>();

        foreach (var type in assembly.GetTypes())
        {
            var sourceLayer = GetLayer(type.Namespace);
            if (sourceLayer is null)
            {
                continue;
            }

            foreach (var referencedType in GetDirectlyReferencedTypes(type))
            {
                var targetLayer = GetLayer(referencedType.Namespace);
                if (targetLayer is null || string.Equals(sourceLayer, targetLayer, StringComparison.Ordinal))
                {
                    continue;
                }

                if (PdfFreeLayers.Contains(sourceLayer) && string.Equals(targetLayer, "SmartPdf.Core.Cos", StringComparison.Ordinal))
                {
                    violations.Add($"{type.FullName} ({sourceLayer}) must not reference {referencedType.FullName} ({targetLayer}).");
                }

                if (LayerRank[targetLayer] > LayerRank[sourceLayer])
                {
                    violations.Add($"{type.FullName} ({sourceLayer}) references higher layer {referencedType.FullName} ({targetLayer}).");
                }
            }
        }

        Assert.Empty(violations);
    }

    private static string? GetLayer(string? ns)
    {
        if (string.IsNullOrEmpty(ns))
        {
            return null;
        }

        foreach (var layer in LayerRank.Keys)
        {
            if (string.Equals(ns, layer, StringComparison.Ordinal)
                || ns.StartsWith(layer + ".", StringComparison.Ordinal))
            {
                return layer;
            }
        }

        return null;
    }

    private static IEnumerable<Type> GetDirectlyReferencedTypes(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        if (type.BaseType is not null)
        {
            yield return type.BaseType;
        }

        foreach (var iface in type.GetInterfaces())
        {
            yield return iface;
        }

        foreach (var field in type.GetFields(flags))
        {
            yield return field.FieldType;
        }

        foreach (var prop in type.GetProperties(flags))
        {
            yield return prop.PropertyType;
        }

        foreach (var method in type.GetMethods(flags))
        {
            yield return method.ReturnType;
            foreach (var param in method.GetParameters())
            {
                yield return param.ParameterType;
            }
        }
    }
}
