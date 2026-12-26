// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;
using NetWasm.Testing.HostGenerator;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class LinkedModuleHostWriterTests
{
    private static readonly byte[] Module = [1, 2, 3];
    private static readonly HostInteropManifest Interop = new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []);

    [Fact]
    public void WritesAProgramWhoseCallerAnswersWasi()
    {
        var programs = new Programs();
        var written = new LinkedModuleHostWriter(
            new Imports([new(new("wasi:random/random@0.3.2", "get-random-u64"), [], [])]), new Finder(null), programs)
            .Write(Module, Interop, "/js");
        Assert.Equal("written", written);
        Assert.Equal((Interop, "/js"), programs.Created);
        Assert.True(programs.Request!.UsesAdapter);
        Assert.Same(Interop, programs.Request.Interop);
        Assert.Equal([new WasmFunctionImport("wasi:random/random@0.3.2", "get-random-u64")], programs.Request.Imports);
    }

    [Fact]
    public void SaysWhatAGeneratedHostCannotDo()
    {
        var writer = new LinkedModuleHostWriter(new Imports([]), new Finder("the program calls x"), new Programs());
        var error = Assert.Throws<InvalidOperationException>(() => writer.Write(Module, Interop, "/js"));
        Assert.Contains("the program calls x", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsAModuleItCannotRead()
    {
        var writer = new LinkedModuleHostWriter(new Imports(null), new Finder(null), new Programs());
        var error = Assert.Throws<InvalidOperationException>(() => writer.Write(Module, Interop, "/js"));
        Assert.Contains("cannot be read", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RequiresItsArguments()
    {
        var writer = new LinkedModuleHostWriter(new Imports([]), new Finder(null), new Programs());
        Assert.Throws<ArgumentNullException>("imports", () => new LinkedModuleHostWriter(null!, new Finder(null), new Programs()));
        Assert.Throws<ArgumentNullException>("unsupported", () => new LinkedModuleHostWriter(new Imports([]), null!, new Programs()));
        Assert.Throws<ArgumentNullException>("programs", () => new LinkedModuleHostWriter(new Imports([]), new Finder(null), null!));
        Assert.Throws<ArgumentNullException>("module", () => writer.Write(null!, Interop, "/js"));
        Assert.Throws<ArgumentNullException>("interop", () => writer.Write(Module, null!, "/js"));
        Assert.Throws<ArgumentException>("helperFolder", () => writer.Write(Module, Interop, " "));
    }

    private sealed class Imports(ImmutableArray<RawCoreFunctionImportSignature>? imports) : IWasmFunctionImportReader
    {
        public ImmutableArray<RawCoreFunctionImportSignature>? Read(byte[] coreModule) =>
            ReferenceEquals(Module, coreModule) ? imports : throw new InvalidOperationException("another module");
    }

    private sealed class Finder(string? unsupported) : IUnsupportedHostFeatureFinder
    {
        public string? Find(JavaScriptHostRequest request) => unsupported;
    }

    private sealed class Programs : IHostProgramWriterFactory, IHostProgramWriter
    {
        public (HostInteropManifest Interop, string HelperFolder) Created { get; private set; }
        public JavaScriptHostRequest? Request { get; private set; }

        public IHostProgramWriter Create(HostInteropManifest interop, string helperFolder)
        {
            Created = (interop, helperFolder);
            return this;
        }

        public string Write(JavaScriptHostRequest request)
        {
            Request = request;
            return "written";
        }
    }
}
