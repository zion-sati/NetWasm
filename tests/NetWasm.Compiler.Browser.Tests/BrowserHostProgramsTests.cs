// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Browser.Hosts;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Browser.Tests;

public sealed class BrowserHostProgramsTests
{
    private static readonly byte[] Module = [0, 97, 115, 109, 1, 0, 0, 0];
    private static readonly HostInteropManifest Interop = new(
        2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], [new("Greet", [], "void")]);
    private static readonly BrowserHostProgramRequest Request = new(Interop, Module, "https://example.com/hosting");

    [Fact]
    public void AModuleGetsItsHostAndTheIdTheHostChecks()
    {
        var program = BrowserHostPrograms.Write(Request);
        var id = new ModuleInterfaceSectionReader().Read(program.Module);
        Assert.Equal(32, id!.Length);
        Assert.Contains($"interfaceId: \"{id}\"", program.Source, StringComparison.Ordinal);
        Assert.Contains("import { createCustomHost } from \"https://example.com/hosting/host-custom.mjs\";", program.Source, StringComparison.Ordinal);
        Assert.Contains("exports: Object.freeze([\"Greet\"])", program.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("fileMounts", program.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void AnotherModuleGetsAnotherId()
    {
        // A custom section "x".
        var other = BrowserHostPrograms.Write(new(Interop, [.. Module, 0, 2, 1, 120], "hosting"));
        var reader = new ModuleInterfaceSectionReader();
        Assert.NotEqual(reader.Read(BrowserHostPrograms.Write(Request).Module), reader.Read(other.Module));
    }

    [Fact]
    public void TheGrantsAndImportsReachTheGenerator()
    {
        var parts = new Parts { Imports = [new(new("wasi:filesystem/types@0.3.2", "[resource-drop]descriptor"), [], [])] };
        var grants = new HostGrants(true, false, true, false);
        var program = parts.Writer().Write(Request with { Grants = grants });
        Assert.Equal((grants, Request.HelperFolder), (parts.Generated!.Grants, parts.HelperFolder));
        Assert.Equal([new("wasi:filesystem/types@0.3.2", "[resource-drop]descriptor")], parts.Generated.Imports);
        Assert.Equal("the program, its entry with files", program.Source);
    }

    [Fact]
    public void WhatNoHostServesIsAnErrorWithItsReason()
    {
        var unsupported = Assert.Throws<CompilerException>(() => new Parts { Unsupported = "the program waits" }.Writer().Write(Request));
        Assert.Equal((DiagnosticCode.ComponentContract, "No JavaScript host can run this app: the program waits."),
            (unsupported.Diagnostic.Code, unsupported.Diagnostic.Message));
        var unreadable = Assert.Throws<CompilerException>(() => new Parts { Imports = null }.Writer().Write(Request));
        Assert.Equal("No JavaScript host can run this app: its module has types NetWasm cannot read.", unreadable.Diagnostic.Message);
    }

    [Fact]
    public void AnAppWithFilesGetsItsMounts()
    {
        var entry = new BrowserHostEntryWriter().Write(new(["A", "B\"C"], "hosting", MountsFiles: true));
        Assert.Contains("export { mountFiles as mount, unmountFiles as unmount, syncFiles as sync };", entry, StringComparison.Ordinal);
        Assert.Contains("hostFiles: fileMounts.hostFiles,", entry, StringComparison.Ordinal);
        Assert.Contains("exports: Object.freeze([\"A\", \"B\\u0022C\"])", entry, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingInputsAreRejected()
    {
        var parts = new Parts();
        Assert.Throws<ArgumentNullException>("interop", () => new BrowserHostProgramRequest(null!, Module, "hosting"));
        Assert.Throws<ArgumentNullException>("module", () => new BrowserHostProgramRequest(Interop, null!, "hosting"));
        Assert.Throws<ArgumentException>("helperFolder", () => new BrowserHostProgramRequest(Interop, Module, " "));
        Assert.Throws<ArgumentNullException>("request", () => BrowserHostPrograms.Write(null!));
        Assert.Throws<ArgumentNullException>("entry", () => new BrowserHostEntryWriter().Write(null!));
        Assert.Throws<ArgumentNullException>("imports", () => new BrowserHostProgramWriter(null!, parts, parts, parts));
        Assert.Throws<ArgumentNullException>("ids", () => new BrowserHostProgramWriter(parts, null!, parts, parts));
        Assert.Throws<ArgumentNullException>("programs", () => new BrowserHostProgramWriter(parts, parts, null!, parts));
        Assert.Throws<ArgumentNullException>("entries", () => new BrowserHostProgramWriter(parts, parts, parts, null!));
    }

    // Every collaborator of the writer, and what the generator was given.
    private sealed class Parts : IWasmFunctionImportReader, IModuleInterfaceIdWriter, IHostProgramGenerator, IBrowserHostEntryWriter
    {
        public ImmutableArray<RawCoreFunctionImportSignature>? Imports { get; init; } = [];
        public string? Unsupported { get; init; }
        public JavaScriptHostRequest? Generated { get; private set; }
        public string? HelperFolder { get; private set; }

        public BrowserHostProgramWriter Writer() => new(this, this, this, this);

        public ImmutableArray<RawCoreFunctionImportSignature>? Read(byte[] module) => Imports;

        public byte[] Write(byte[] coreModule, string id) => coreModule;

        public GeneratedHostProgram Generate(JavaScriptHostRequest request, string helperFolder)
        {
            (Generated, HelperFolder) = (request, helperFolder);
            return Unsupported is null ? new("the program", null) : new(null, Unsupported);
        }

        public string Write(BrowserHostEntry entry) => entry.MountsFiles ? ", its entry with files" : ", its entry";
    }
}
