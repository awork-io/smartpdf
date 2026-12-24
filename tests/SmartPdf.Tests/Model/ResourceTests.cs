using SmartPdf.Core.Model;
using Xunit;

namespace SmartPdf.Tests.Model;

public sealed class ResourceTests
{
    [Fact]
    [Spec("API-001/R3")]
    public void DefaultResolver_NeverLoadsExternalLocations()
    {
        var existing = Path.Combine(RepositoryLayout.Root, "SmartPdf.slnx");
        ResourceMap resources =
        [
            new("file", ResourceSource.External(existing)),
            new("url", ResourceSource.External("https://example.com/logo.png")),
        ];

        Assert.Null(resources.Resolve("file"));
        Assert.Null(resources.Resolve("url"));
        Assert.Null(DenyAllResourceResolver.Instance.Resolve("file", new ExternalResource(existing)));
    }

    [Fact]
    [Spec("API-001/R3")]
    public void HostResolver_LoadsExternalLocations()
    {
        ResourceMap resources = [new("logo", ResourceSource.External("logo-key"))];

        var bytes = resources.Resolve("logo", new StubResolver());

        Assert.Equal([1, 2, 3], Assert.NotNull(bytes).ToArray());
        Assert.Null(resources.Resolve("unknown", new StubResolver()));
    }

    [Fact]
    [Spec("API-001/R3")]
    public void InlineResources_NeedNoResolverAndAreCopied()
    {
        byte[] data = [4, 5];
        ResourceMap resources = [new("logo", ResourceSource.Inline(data))];
        data[0] = 9;

        Assert.Equal([4, 5], Assert.NotNull(resources.Resolve("logo")).ToArray());
        Assert.Equal(ResourceSource.Inline(new byte[] { 4, 5 }), resources["logo"]);
    }

    [Fact]
    [Spec("API-001/R3")]
    public void ResourceMap_ComparesByContentAndRejectsDuplicateNames()
    {
        ResourceMap first = [new("a", ResourceSource.External("1")), new("b", ResourceSource.External("2"))];
        ResourceMap second = [new("b", ResourceSource.External("2")), new("a", ResourceSource.External("1"))];

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Equal(["a", "b"], second.Keys);
        Assert.Throws<ArgumentException>(() => ResourceMap.Create(
        [
            new("a", ResourceSource.External("1")),
            new("a", ResourceSource.External("1")),
        ]));
    }

    private sealed class StubResolver : IResourceResolver
    {
        public ReadOnlyMemory<byte>? Resolve(string name, ExternalResource resource) =>
            resource.Location == "logo-key" ? new byte[] { 1, 2, 3 } : null;
    }
}
