// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.Artifacts;

namespace NetWasm.Compiler.Tasks.Tests.Artifacts;

public sealed class RawBindingManifestReaderTests : IDisposable
{
    private const string First = """{"interface":"a:b/c","name":"one","parameters":["i32"],"results":[]}""";
    private const string Second = """{"interface":"a:b/c","name":"two","parameters":[],"results":["i64"]}""";

    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void ReadsTheImportsAndModulesAManifestLists(string target)
    {
        var manifest = Read(Manifest(target: $"\"{target}\"", imports: $"[{First},{Second}]", modules: """["env","js"]"""), target);

        Assert.Equal((2, target), (manifest.SchemaVersion, manifest.Target));
        Assert.Collection(manifest.RequiredImports,
            import =>
            {
                Assert.Equal(("a:b/c", "one"), (import.Interface, import.Name));
                Assert.Equal(["i32"], import.Parameters);
                Assert.Empty(import.Results);
            },
            import =>
            {
                Assert.Equal(("a:b/c", "two"), (import.Interface, import.Name));
                Assert.Empty(import.Parameters);
                Assert.Equal(["i64"], import.Results);
            });
        Assert.Equal(["env", "js"], manifest.ImportModules);
    }

    public static TheoryData<string, string> Rejected() => new()
    {
        { "[]", "raw binding manifest has an invalid shape" },
        { "{}", "raw binding manifest shape is invalid" },
        { """{"schemaVersion":2,"target":"wasm32","requiredImports":[],"modules":[]}""", "raw binding manifest shape is invalid" },
        { Manifest(version: "1"), "raw binding manifest schema version is unsupported" },
        { Manifest(target: "\"wasm128\""), "raw binding manifest target is invalid" },
        { Manifest(target: "\"wasm64\""), "raw binding manifest target is invalid" },
        { Manifest(imports: "{}"), "raw binding imports has an invalid shape" },
        { Manifest(imports: "[1]"), "raw binding import has an invalid shape" },
        { Manifest(imports: """[{"interface":"a:b/c"}]"""), "raw binding manifest shape is invalid" },
        { Manifest(imports: $"[{First.Replace("a:b/c", " ")}]"), "raw binding interface is invalid" },
        { Manifest(imports: $"[{First.Replace("\"one\"", "null")}]"), "raw binding name is invalid" },
        { Manifest(imports: $"[{First.Replace("""["i32"]""", "1")}]"), "raw binding parameters has an invalid shape" },
        { Manifest(imports: $"[{First.Replace("i32", "")}]"), "raw binding parameters are invalid" },
        { Manifest(imports: $"[{First.Replace("\"results\":[]", "\"results\":[null]")}]"), "raw binding results are invalid" },
        { Manifest(imports: $"[{First},{First}]"), "raw binding imports contain a duplicate identity" },
        { Manifest(imports: $"[{Second},{First}]"), "raw binding imports are not canonical" },
        { Manifest(modules: """["js","env"]"""), "raw binding import modules are not canonical" },
        { Manifest(modules: """["env","env"]"""), "raw binding import modules are not canonical" },
    };

    [Theory]
    [MemberData(nameof(Rejected))]
    public void RejectsAManifestTheCompilerDoesNotWrite(string manifest, string message) =>
        Assert.Equal(message, Assert.Throws<InvalidDataException>(() => Read(manifest, "wasm32")).Message);

    [Fact]
    public void NeedsAPathAndATarget()
    {
        var reader = new RawBindingManifestReader();

        Assert.ThrowsAny<ArgumentException>(() => reader.Read(" ", "wasm32"));
        Assert.ThrowsAny<ArgumentException>(() => reader.Read(_path, " "));
    }

    private RawBindingManifest Read(string manifest, string target)
    {
        File.WriteAllText(_path, manifest);
        return new RawBindingManifestReader().Read(_path, target);
    }

    private static string Manifest(string version = "2", string target = "\"wasm32\"", string imports = "[]",
        string modules = "[]") =>
        $$"""{"schemaVersion":{{version}},"target":{{target}},"requiredImports":{{imports}},"importModules":{{modules}}}""";
}
