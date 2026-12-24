// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm;
using NetWasm.Testing.CompilerHost;

namespace NetWasm.Testing.CompilerHost.Tests;

public sealed class CompilerHostArtifactFormatterTests
{
    private readonly CompilerHostArtifactFormatter _formatter = new CompilerHostArtifactFormatter();

    [Theory]
    [InlineData(WasmTarget.Wasm32, "wasm32", 4)]
    [InlineData(WasmTarget.Wasm64, "wasm64", 8)]
    public void FormatsBothLinkedContractsWithTargetLocalLayout(WasmTarget target, string name, int width)
    {
        var request = Request with
        {
            Target = target,
            RuntimeLayoutPath = "layout.json",
            InteropManifestPath = "interop.json",
            EmitStackTrace = true,
            MethodSymbolsPath = "symbols.json",
        };
        var result = Result with
        {
            InteropManifest = new(1, name, new(0, 1, 0), new(width, 8, 12, 8, 16, 0, width), [], []),
            RuntimeFeatures = ["finalization", "array-set-value"],
            NativeImports =
            [
                new("libc", "pow", [WasmValueType.F64, WasmValueType.F64], WasmValueType.F64),
                new("libc", "modf", [WasmValueType.F64, WasmValueType.I32], WasmValueType.F64),
                new("__Internal", "reset", [], null),
            ],
        };

        var artifacts = ((ICompilerHostArtifactFormatter)_formatter).Format(request, result);

        Assert.Equal(["module.wasm", "symbols.json", "layout.json", "interop.json"],
            artifacts.Select(artifact => artifact.Path));
        Assert.Equal(result.ApplicationModule, artifacts[0].Bytes);
        Assert.Equal(result.MethodSymbols!.Bytes, artifacts[1].Bytes);
        using var layout = JsonDocument.Parse(artifacts[2].Bytes.AsMemory());
        Assert.Equal(7, layout.RootElement.EnumerateObject().Count());
        Assert.Equal(3, layout.RootElement.GetProperty("schemaVersion").GetInt32());
        // The program's runtime features in ordinal order, as nwc writes them: the linked runtime keeps only those.
        Assert.Equal(["array-set-value", "finalization"],
            layout.RootElement.GetProperty("runtimeFeatures").EnumerateArray().Select(feature => feature.GetString()));
        Assert.Empty(layout.RootElement.GetProperty("importModules").EnumerateArray());
        Assert.Equal(name, layout.RootElement.GetProperty("target").GetString());
        Assert.Equal(1234, layout.RootElement.GetProperty("applicationStaticDataEnd").GetInt32());
        // The reached native imports in nwc's form, so a linked test runtime exports the C library's (Math's libm).
        var imports = layout.RootElement.GetProperty("nativeImports").EnumerateArray().ToArray();
        Assert.Equal(["libc", "libc", "__Internal"], imports.Select(import => import.GetProperty("libraryName").GetString()));
        Assert.Equal(["pow", "modf", "reset"], imports.Select(import => import.GetProperty("entryPoint").GetString()));
        Assert.Equal(["f64", "i32"],
            imports[1].GetProperty("parameters").EnumerateArray().Select(parameter => parameter.GetString()));
        Assert.Equal("f64", imports[0].GetProperty("returnType").GetString());
        Assert.Equal(JsonValueKind.Null, imports[2].GetProperty("returnType").ValueKind);
        using var interop = JsonDocument.Parse(artifacts[3].Bytes.AsMemory());
        Assert.Equal(1, interop.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(name, interop.RootElement.GetProperty("target").GetString());
        Assert.Equal(width, interop.RootElement.GetProperty("targetLayout").GetProperty("managedReferenceSize").GetInt32());
        Assert.Empty(interop.RootElement.GetProperty("imports").EnumerateArray());
        Assert.Empty(interop.RootElement.GetProperty("exports").EnumerateArray());
    }

    [Fact]
    public void NativeCallbacksBringTheirObjectFileAndTheLayoutThatNamesIt()
    {
        var result = Result with
        {
            NativeCallbackSupport = new(
                [7, 8, 9], "digest",
                [
                    new("native_a", "runtime_a", "export_a", "getter_a", [WasmValueType.I32, WasmValueType.F64], WasmValueType.I64),
                    new("native_b", "runtime_b", "export_b", null, [], null),
                ],
                ["export_a", "export_b"], ["getter_a", "calli_1", "calli_2"])
            {
                Trampolines = ["calli_1", "calli_2"],
                AskingTrampolines = ["calli_2"],
            },
        };

        var artifacts = ((ICompilerHostArtifactFormatter)_formatter).Format(
            Request with { RuntimeLayoutPath = Path.Combine("run", "layout.json") }, result);

        Assert.Equal(["module.wasm", Path.Combine("run", "layout.callbacks.o"), Path.Combine("run", "layout.json")],
            artifacts.Select(artifact => artifact.Path));
        Assert.Equal(new byte[] { 7, 8, 9 }, artifacts[1].Bytes);
        using var layout = JsonDocument.Parse(artifacts[2].Bytes.AsMemory());
        Assert.Equal(4, layout.RootElement.GetProperty("schemaVersion").GetInt32());
        var support = layout.RootElement.GetProperty("nativeCallbackSupport");
        Assert.Equal("layout.callbacks.o", support.GetProperty("fileName").GetString());
        Assert.Equal("digest", support.GetProperty("sha256").GetString());
        Assert.Equal(["export_a", "export_b"], Names(support, "temporaryApplicationExports"));
        Assert.Equal(["getter_a", "calli_1", "calli_2"], Names(support, "temporaryRuntimeExports"));
        Assert.Equal(["calli_1", "calli_2"], Names(support, "trampolines"));
        Assert.Equal(["calli_2"], Names(support, "askingTrampolines"));
        var callbacks = support.GetProperty("callbacks").EnumerateArray().ToArray();
        Assert.Equal(["native_a", "native_b"], callbacks.Select(callback => callback.GetProperty("nativeSymbol").GetString()));
        Assert.Equal(["runtime_a", "runtime_b"], callbacks.Select(callback => callback.GetProperty("runtimeImportSymbol").GetString()));
        Assert.Equal(["export_a", "export_b"], callbacks.Select(callback => callback.GetProperty("applicationExportName").GetString()));
        Assert.Equal(["getter_a", null], callbacks.Select(callback => callback.GetProperty("runtimeGetterExportName").GetString()));
        Assert.Equal(["i32", "f64"], Names(callbacks[0], "parameters"));
        Assert.Equal("i64", callbacks[0].GetProperty("returnType").GetString());
        Assert.Equal(JsonValueKind.Null, callbacks[1].GetProperty("returnType").ValueKind);

        static IEnumerable<string?> Names(JsonElement owner, string property) =>
            owner.GetProperty(property).EnumerateArray().Select(name => name.GetString());
    }

    [Fact]
    public void RequestsWithoutSidecarsGetASnapshotOfTheModuleBytes()
    {
        var result = Result with { InteropManifest = null!, MethodSymbols = null };

        var artifact = Assert.Single(((ICompilerHostArtifactFormatter)_formatter).Format(Request, result));
        result.ApplicationModule[0] = 99;

        Assert.Equal("module.wasm", artifact.Path);
        Assert.Equal(new byte[] { 0, 97, 115, 109 }, artifact.Bytes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SidecarsCanBeRequestedIndependently(bool layout)
    {
        var request = Request with
        {
            RuntimeLayoutPath = layout ? "layout.json" : null,
            InteropManifestPath = layout ? null : "interop.json",
        };

        var artifacts = ((ICompilerHostArtifactFormatter)_formatter).Format(request, Result);

        Assert.Equal(2, artifacts.Length);
        Assert.Equal(layout ? "layout.json" : "interop.json", artifacts[1].Path);
    }

    [Fact]
    public void RejectsMissingRequestedArtifactData()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ((ICompilerHostArtifactFormatter)_formatter).Format(Request with { EmitStackTrace = true }, Result with { MethodSymbols = null }));
        Assert.Throws<ArgumentNullException>(() =>
            ((ICompilerHostArtifactFormatter)_formatter).Format(Request with { InteropManifestPath = "interop.json" }, Result with { InteropManifest = null! }));
        Assert.Throws<ArgumentNullException>(() =>
            ((ICompilerHostArtifactFormatter)_formatter).Format(Request, Result with { ApplicationModule = null! }));
    }

    [Fact]
    public void RejectsInvalidLayoutValues()
    {
        var request = Request with { RuntimeLayoutPath = "layout.json" };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ((ICompilerHostArtifactFormatter)_formatter).Format(request with { Target = (WasmTarget)99 }, Result));
        Assert.Throws<InvalidOperationException>(() =>
            ((ICompilerHostArtifactFormatter)_formatter).Format(request, Result with { StaticDataEnd = -1 }));
        using var layout = JsonDocument.Parse(((ICompilerHostArtifactFormatter)_formatter).Format(request, Result with { StaticDataEnd = 0 })[1].Bytes.AsMemory());
        Assert.Equal(0, layout.RootElement.GetProperty("applicationStaticDataEnd").GetInt32());
    }

    [Fact]
    public void RejectsNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => ((ICompilerHostArtifactFormatter)_formatter).Format(null!, Result));
        Assert.Throws<ArgumentNullException>(() => ((ICompilerHostArtifactFormatter)_formatter).Format(Request, null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void RejectsMissingRequiredOutputPaths(string? path)
    {
        Assert.ThrowsAny<ArgumentException>(() => ((ICompilerHostArtifactFormatter)_formatter).Format(Request with { ModulePath = path! }, Result));
        Assert.ThrowsAny<ArgumentException>(() => ((ICompilerHostArtifactFormatter)_formatter).Format(Request with
        {
            EmitStackTrace = true,
            MethodSymbolsPath = path,
        }, Result));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("module.wasm")]
    public void RejectsEmptyOrConflictingSidecarPaths(string path)
    {
        Assert.Throws<ArgumentException>(() => ((ICompilerHostArtifactFormatter)_formatter).Format(Request with { RuntimeLayoutPath = path }, Result));
        Assert.Throws<ArgumentException>(() => ((ICompilerHostArtifactFormatter)_formatter).Format(Request with { InteropManifestPath = path }, Result));
        Assert.Throws<ArgumentException>(() => ((ICompilerHostArtifactFormatter)_formatter).Format(Request with { EmitStackTrace = true, MethodSymbolsPath = path }, Result));
    }

    private static CompilationRequest Request => new(
        "entry.dll", [], "Entry", "Run", [], WasmTarget.Wasm32, null, [],
        ImmutableDictionary<string, string>.Empty, "module.wasm");

    private static CompilationResult Result => new(
        [0, 97, 115, 109], null!, null!,
        new(1, "wasm32", new(0, 1, 0), new(4, 8, 12, 8, 16, 0, 4), [], []), 1234)
    {
        MethodSymbols = new(NetWasm.Compiler.Symbols.SymbolSidecarKind.Method, [1, 2, 3]),
    };
}
