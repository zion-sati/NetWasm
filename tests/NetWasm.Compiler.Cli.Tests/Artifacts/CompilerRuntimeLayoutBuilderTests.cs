// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.Compiler.Wasm;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

// The runtime layout sidecar, over a fake of the feature list.
public sealed class CompilerRuntimeLayoutBuilderTests
{
    private readonly CompilerRuntimeLayoutBuilder _builder = new(new Features());

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new CompilerRuntimeLayoutBuilder(null!));
        Assert.Throws<ArgumentNullException>(() => _builder.Build(null!, "app.callbacks.o"));
        Assert.Throws<ArgumentNullException>(() => _builder.Build(CliTestData.Compilation(), null!));
    }

    [Fact]
    public void ACompilationWithoutNativeCallbacksIsSchemaThreeOfItsFacts()
    {
        var entryPoint = new ManagedExecutableEntryPointAbi(ManagedExecutableParameterShape.StringArray, ManagedExecutableReturnShape.ExitCode);
        var nativeImports = new[] { new WasmNativeImport("mule", "compute", [WasmValueType.I32], WasmValueType.F64) };
        var compilation = CliTestData.Compilation("wasm64", entryPoint: entryPoint, nativeImports: [.. nativeImports]);

        var layout = _builder.Build(compilation, "out/app.callbacks.o");

        Assert.Equal(3, layout.SchemaVersion);
        Assert.Equal("wasm64", layout.Target);
        Assert.Equal(65_537, layout.ApplicationStaticDataEnd);
        Assert.Equal(entryPoint, layout.ManagedExecutableEntryPoint);
        Assert.Equal(["listed"], layout.RuntimeFeatures);
        Assert.Equal(nativeImports, layout.NativeImports);
        Assert.Equal(compilation.InteropManifest.ImportModules, layout.ImportModules);
        Assert.Null(layout.NativeCallbackSupport);
    }

    [Fact]
    public void NativeCallbacksMakeItSchemaFourNamingTheObjectFileAndCarryingTheSupport()
    {
        var support = CliTestData.CallbackSupport(WasmValueType.I32) with { Trampolines = ["netwasm_calli_ii"] };
        var compilation = CliTestData.Compilation(nativeCallbackSupport: support);

        var layout = _builder.Build(compilation, "out/app.callbacks.o");

        Assert.Equal(4, layout.SchemaVersion);
        var callbacks = layout.NativeCallbackSupport!;
        Assert.Equal("app.callbacks.o", callbacks.FileName);
        Assert.Equal(support.Sha256, callbacks.Sha256);
        Assert.Equal(support.Callbacks, callbacks.Callbacks);
        Assert.Equal(support.TemporaryApplicationExports, callbacks.TemporaryApplicationExports);
        Assert.Equal(support.TemporaryRuntimeExports, callbacks.TemporaryRuntimeExports);
        Assert.Equal(["netwasm_calli_ii"], callbacks.Trampolines);
    }

    private sealed class Features : ICompilerRuntimeFeatureLister
    {
        public string[] List(ManagedModuleCompilation compilation) => ["listed"];
    }
}
