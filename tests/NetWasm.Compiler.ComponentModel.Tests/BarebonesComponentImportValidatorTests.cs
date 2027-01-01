// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests;

// A barebones program writes the canonical ABI's import names itself, so what is checked is where each import comes from.
public sealed class BarebonesComponentImportValidatorTests
{
    [Theory]
    [InlineData("wasi:cli/stdout@0.3.2", "write-via-stream")]
    [InlineData("wasi:cli/stdout@0.3.2", "[async-lower][stream-write-0]write-via-stream")]
    [InlineData("my:game/score", "add")]
    [InlineData("$root", "[waitable-set-new]")]
    [InlineData("[export]$root", "[task-cancel]")]
    [InlineData("[export]wasi:http/handler@0.3.2", "[task-return]handle")]
    public void AnImportNamedAsTheCanonicalAbiDoesIsAllowed(string module, string name)
    {
        var imports = new RecordingImports(new WasmModuleImport(module, name));

        new BarebonesComponentImportValidator(imports).Validate(Request());

        Assert.Equal(["application.wasm"], imports.Paths);
    }

    [Theory]
    [InlineData("env")]
    [InlineData("wasi:cli")]
    [InlineData("cli/stdout")]
    [InlineData(":cli/stdout")]
    [InlineData("wasi:/stdout")]
    [InlineData("root")]
    [InlineData("")]
    public void AnImportFromNoWitInterfaceIsRefused(string module)
    {
        var validator = new BarebonesComponentImportValidator(new RecordingImports(new WasmModuleImport("$root", "[waitable-set-new]"), new WasmModuleImport(module, "now")));

        var exception = Assert.Throws<CompilerException>(() => validator.Validate(Request()));

        Assert.Equal(DiagnosticCode.ComponentContract, exception.Diagnostic.Code);
        Assert.Contains($"'now' is imported from '{module}', which is no WIT interface.", exception.Message, StringComparison.Ordinal);
        Assert.Contains("set OutputType to CoreModule", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PreviewOneIsRefusedByItsName()
    {
        var validator = new BarebonesComponentImportValidator(new RecordingImports(new WasmModuleImport("wasi_snapshot_preview1", "fd_write")));

        var exception = Assert.Throws<CompilerException>(() => validator.Validate(Request()));

        Assert.Contains("'fd_write' is imported from 'wasi_snapshot_preview1', WASI Preview 1, which only a plain module can use.",
            exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WhatItNeedsIsRequired()
    {
        var imports = new RecordingImports();

        Assert.Throws<ArgumentNullException>(() => new BarebonesComponentImportValidator(null!));
        Assert.Throws<ArgumentNullException>(() => new BarebonesComponentImportValidator(imports).Validate(null!));
    }

    private static ComponentBuildRequest Request() => new("application.wasm", null, "world.wit", null, "output.wasm",
        ComponentTarget.Wasm32Wasi03, new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None));

    private sealed class RecordingImports(params WasmModuleImport[] imports) : IWasmModuleImportReader
    {
        public List<string> Paths { get; } = [];

        public ImmutableArray<WasmModuleImport> Read(string modulePath)
        {
            Paths.Add(modulePath);
            return [.. imports];
        }
    }
}
