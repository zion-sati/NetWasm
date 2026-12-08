// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests;

// A component may reference a library whose JavaScript modules it never calls: only an import from a listed module,
// in the application module or in the runtime module a native archive links into, stops the build.
public sealed class ComponentImportModuleValidatorTests
{
    private static readonly ImmutableArray<WasmModuleImport> RuntimeImports =
    [
        new("netwasm.host.v1", "interop_string_length"),
        new("wasi:cli/stdout@0.3.2", "[async-lower][stream-write-0]write-via-stream"),
    ];

    [Fact]
    public void ADeclaredModuleNeitherModuleImportsFromIsAllowed()
    {
        var imports = new RecordingImports(new()
        {
            ["application.wasm"] = [new("netwasm.runtime.v1", "allocate")],
            ["runtime.wasm"] = RuntimeImports,
        });

        new ComponentImportModuleValidator(imports).Validate(Request(["NetWasm.Browser.clipboard", "host_ui"]));

        Assert.Equal(["application.wasm", "runtime.wasm"], imports.Paths);
    }

    [Fact]
    public void WithoutDeclaredModulesNothingIsRead()
    {
        var imports = new RecordingImports([]);
        var validator = new ComponentImportModuleValidator(imports);

        validator.Validate(Request([]));
        validator.Validate(Request(default));

        Assert.Empty(imports.Paths);
    }

    [Theory]
    [InlineData("application.wasm", "Lib.m", "f")]
    [InlineData("application.wasm", "host_ui", "create_node")]
    [InlineData("runtime.wasm", "host_gl", "draw")]
    public void AnImportFromADeclaredModuleNeedsRawOutput(string path, string module, string name)
    {
        var files = new Dictionary<string, ImmutableArray<WasmModuleImport>>
        {
            ["application.wasm"] = [new("netwasm.runtime.v1", "allocate")],
            ["runtime.wasm"] = RuntimeImports,
        };
        files[path] = files[path].Add(new(module, name));
        var validator = new ComponentImportModuleValidator(new RecordingImports(files));

        var exception = Assert.Throws<CompilerException>(() => validator.Validate(Request(["Lib.m", "host_gl", "host_ui"])));

        Assert.Equal(DiagnosticCode.ComponentContract, exception.Diagnostic.Code);
        Assert.Contains($"'{name}' is imported from '{module}', which needs raw WebAssembly output", exception.Message);
        Assert.Contains("A component imports host functions through WIT.", exception.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AComponentWithoutARuntimeModuleChecksTheApplicationAlone(string? runtime)
    {
        var imports = new RecordingImports(new() { ["application.wasm"] = [] });

        new ComponentImportModuleValidator(imports).Validate(Request(["Lib.m"]) with { RuntimeModulePath = runtime! });

        Assert.Equal(["application.wasm"], imports.Paths);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ComponentImportModuleValidator(null!));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentImportModuleValidator(new RecordingImports([])).Validate(null!));
    }

    private static ComponentBuildRequest Request(ImmutableArray<string> importModules) => new(
        "application.wasm",
        "runtime.wasm",
        "command.wit",
        "command",
        "application.component.wasm",
        ComponentTarget.Wasm32Wasi02,
        new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None) { ImportModules = importModules });

    private sealed class RecordingImports(Dictionary<string, ImmutableArray<WasmModuleImport>> files) :
        IWasmModuleImportReader
    {
        public List<string> Paths { get; } = [];

        public ImmutableArray<WasmModuleImport> Read(string modulePath)
        {
            Paths.Add(modulePath);
            return files[modulePath];
        }
    }
}
