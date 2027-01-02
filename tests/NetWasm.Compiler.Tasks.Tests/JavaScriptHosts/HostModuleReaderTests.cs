// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.Tasks.JavaScriptHosts;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.Tests.JavaScriptHosts;

public sealed class HostModuleReaderTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void ReadsTheImportsAndTheIdOfTheFile()
    {
        File.WriteAllBytes(_path, [1, 2]);
        var parts = new Parts([new(new("app", "f"), [], [])], "the-id");
        var module = new HostModuleReader(parts, parts, parts).Read(_path);
        Assert.Equal([new WasmFunctionImport("app", "f")], module!.Imports);
        Assert.Equal("the-id", module.InterfaceId);
        Assert.All(parts.Modules, bytes => Assert.Equal([1, 2], bytes));
    }

    [Theory]
    [InlineData("netwasm.entry.callback", true)]
    [InlineData("run", false)]
    public void AnAsynchronousMainExportsItsCallback(string export, bool expected)
    {
        var parts = new Parts([], "the-id") { Export = export };
        Assert.Equal(expected, new HostModuleReader(parts, parts, parts).Read(_path)!.HasAsynchronousMain);
    }

    [Fact]
    public void AModuleWithUnknownTypesIsNotRead()
    {
        var parts = new Parts(null, null);
        Assert.Null(new HostModuleReader(parts, parts, parts).Read(_path));
    }

    [Fact]
    public void AModuleThatLostItsIdIsNamed()
    {
        var parts = new Parts([], null);
        var failure = Assert.Throws<InvalidTaskInputException>(() => new HostModuleReader(parts, parts, parts).Read(_path));
        Assert.StartsWith(_path + " has no netwasm.interface section.", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var parts = new Parts([], "the-id");
        Assert.Throws<ArgumentNullException>("imports", () => new HostModuleReader(null!, parts, parts));
        Assert.Throws<ArgumentNullException>("interfaces", () => new HostModuleReader(parts, null!, parts));
        Assert.Throws<ArgumentNullException>("exports", () => new HostModuleReader(parts, parts, null!));
        Assert.Throws<ArgumentException>("modulePath", () => new HostModuleReader(parts, parts, parts).Read(" "));
    }

    private sealed class Parts(ImmutableArray<RawCoreFunctionImportSignature>? imports, string? id) :
        IWasmFunctionImportReader, IModuleInterfaceSectionReader, IWasmFunctionExportFinder
    {
        public string? Export { get; init; }

        public List<byte[]> Modules { get; } = [];

        ImmutableArray<RawCoreFunctionImportSignature>? IWasmFunctionImportReader.Read(byte[] coreModule)
        {
            Modules.Add(coreModule);
            return imports;
        }

        string? IModuleInterfaceSectionReader.Read(byte[] coreModule)
        {
            Modules.Add(coreModule);
            return id;
        }

        bool IWasmFunctionExportFinder.Finds(byte[] coreModule, string name)
        {
            Modules.Add(coreModule);
            return name == Export;
        }
    }
}
