// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.JavaScriptHosts;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.Tests.JavaScriptHosts;

public sealed class HostProgramFileWriterTests
{
    private static readonly HostGrants Grants = new(true, false, true, false);
    private static readonly HostProgramRequest Request = new("interop.json", "wasm32", "App.wasm", "file:///hosting", "program.mjs", Grants);

    [Fact]
    public void AServedProgramIsWrittenFromItsInteropAndImports()
    {
        var parts = new Parts();
        ImmutableArray<ServedWasiInterface> served = [new("wasi:random/random", null)];
        Assert.Equal(new(null, false), parts.Writer().Write(Request with { ServedInterfaces = served, RelaxedSimd = true, UsesAdapter = true }));
        Assert.Equal(("interop.json", "wasm32", "App.wasm"), (parts.ManifestPath, parts.Target, parts.ModulePath));
        Assert.Equal("file:///hosting", parts.HelperFolder);
        Assert.Equal(new JavaScriptHostRequest(parts.Interop, parts.Module!.Imports, "the-id") { Grants = Grants, RelaxedSimd = true, ServedInterfaces = served, UsesAdapter = true }, parts.Written);
        Assert.Equal(("program.mjs", "the program"), parts.File);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACommandSaysWhetherItsMainIsAsynchronous(bool asynchronous)
    {
        var parts = new Parts { Module = new([], "the-id", asynchronous) };
        parts.Writer().Write(Request with { IsCommand = true });
        Assert.Equal(new HostCommand(asynchronous), parts.Written!.Command);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACollectorThatNeverCollectsReachesTheGenerator(bool never)
    {
        var parts = new Parts();
        parts.Writer().Write(Request with { NeverCollects = never });
        Assert.Equal(never, parts.Written!.NeverCollects);
    }

    [Fact]
    public void AProgramThatUsesFilesIsReported()
    {
        var parts = new Parts { Module = new([new("wasi:filesystem/types@0.3.2", "[resource-drop]descriptor")], "the-id", false) };
        Assert.Equal(new(null, true) { ReadsSymbols = true }, parts.Writer().Write(Request));
    }

    [Fact]
    public void AProgramThatTakesItsNamesFromTheHostIsReported()
    {
        var parts = new Parts { Module = new([new("netwasm.host.v1", "symbols_read")], "the-id", false) };
        Assert.Equal(new(null, false) { ReadsSymbols = true }, parts.Writer().Write(Request));
    }

    [Fact]
    public void WhatIsNotServedIsNamedAndNothingIsWritten()
    {
        var unreadable = new Parts { Module = null };
        Assert.Equal(new("the program's module has types the build cannot read", false), unreadable.Writer().Write(Request));
        var unsupported = new Parts { Unsupported = "the program waits" };
        Assert.Equal(new("the program waits", false), unsupported.Writer().Write(Request));
        Assert.All([unreadable, unsupported], parts => Assert.Null(parts.File));
    }

    [Fact]
    public void MissingPartsAreRejected()
    {
        var parts = new Parts();
        Assert.Throws<ArgumentNullException>("manifests", () => new HostProgramFileWriter(null!, parts, parts, parts));
        Assert.Throws<ArgumentNullException>("modules", () => new HostProgramFileWriter(parts, null!, parts, parts));
        Assert.Throws<ArgumentNullException>("programs", () => new HostProgramFileWriter(parts, parts, null!, parts));
        Assert.Throws<ArgumentNullException>("files", () => new HostProgramFileWriter(parts, parts, parts, null!));
        Assert.Throws<ArgumentNullException>("request", () => parts.Writer().Write(null!));
    }

    // Every collaborator of the writer, and what each was given.
    private sealed class Parts : IHostInteropManifestReader, IHostModuleReader, IHostProgramGenerator, IByteArtifactWriter
    {
        public HostInteropManifest Interop { get; } =
            new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []);
        public HostModule? Module { get; init; } = new([new("app", "f")], "the-id", true);
        public string? Unsupported { get; init; }
        public string? ManifestPath { get; private set; }
        public string? Target { get; private set; }
        public string? ModulePath { get; private set; }
        public string? HelperFolder { get; private set; }
        public JavaScriptHostRequest? Written { get; private set; }
        public (string Path, string Text)? File { get; private set; }

        public HostProgramFileWriter Writer() => new(this, this, this, this);

        HostInteropManifest IHostInteropManifestReader.Read(string path, string target)
        {
            (ManifestPath, Target) = (path, target);
            return Interop;
        }

        HostModule? IHostModuleReader.Read(string modulePath)
        {
            ModulePath = modulePath;
            return Module;
        }

        GeneratedHostProgram IHostProgramGenerator.Generate(JavaScriptHostRequest request, string helperFolder)
        {
            (Written, HelperFolder) = (request, helperFolder);
            return Unsupported is null ? new("the program", null) : new(null, Unsupported);
        }

        void IByteArtifactWriter.Write(string path, byte[] bytes) => File = (path, Encoding.UTF8.GetString(bytes));
    }
}
