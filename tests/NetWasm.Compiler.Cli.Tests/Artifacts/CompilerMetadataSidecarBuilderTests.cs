// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

// The compiler metadata sidecar, over a fake of the feature list.
public sealed class CompilerMetadataSidecarBuilderTests
{
    private readonly CompilerMetadataSidecarBuilder _builder = new(new Features());

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new CompilerMetadataSidecarBuilder(null!));
        Assert.Throws<ArgumentNullException>(() => _builder.Build(null!));
    }

    [Fact]
    public void ItIsSchemaOneOfTheTargetTheListedFeaturesAndEachFunctionImport()
    {
        var compilation = CliTestData.Compilation(
            "wasm64",
            functionImports:
            [
                new("host", "call", WasmFunctionType.Create(CliValueKind.I4, CliValueKind.ManagedAddress)),
                new("host", "tick", WasmFunctionType.Create(CliValueKind.Void)),
            ]);

        var metadata = _builder.Build(compilation);

        Assert.Equal(1, metadata.SchemaVersion);
        Assert.Equal("wasm64", metadata.Target);
        Assert.Equal(["listed"], metadata.RuntimeFeatures);
        Assert.Equal(["host:call", "host:tick"], metadata.FunctionImports.Select(import => import.Module + ":" + import.Name));
        Assert.Equal([CliValueKind.ManagedAddress], metadata.FunctionImports[0].Parameters.ToArray());
        Assert.Equal(CliValueKind.I4, metadata.FunctionImports[0].Result);
        Assert.Empty(metadata.FunctionImports[1].Parameters);
        Assert.Equal(CliValueKind.Void, metadata.FunctionImports[1].Result);
    }

    [Fact]
    public void UnsetFunctionImportsAreNone() => Assert.Empty(_builder.Build(CliTestData.Compilation()).FunctionImports);

    private sealed class Features : ICompilerRuntimeFeatureLister
    {
        public string[] List(ManagedModuleCompilation compilation) => ["listed"];
    }
}
