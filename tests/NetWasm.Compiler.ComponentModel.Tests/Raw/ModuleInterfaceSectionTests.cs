// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Raw;

public sealed class ModuleInterfaceSectionTests : IDisposable
{
    // (type (func)) (import "app" "f" (func (type 0)))
    private static readonly byte[] Module = [0, 97, 115, 109, 1, 0, 0, 0, 1, 4, 1, 0x60, 0, 0, 2, 9, 1, 3, 97, 112, 112, 1, 102, 0, 0];

    private readonly string _directory = Directory.CreateTempSubdirectory("netwasm-interface-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void TheIdIsTheSameForTheSameInterface()
    {
        var id = IdOf(Module, "interop", "1.0");
        Assert.Matches("^[0-9a-f]{32}$", id);
        Assert.Equal(id, IdOf(Module, "interop", "1.0"));
        // A section the host does not read changes nothing.
        Assert.Equal(id, IdOf([.. Module, 0, 2, 1, 120], "interop", "1.0"));
    }

    [Fact]
    public void AnythingTheHostIsWrittenFromChangesTheId()
    {
        byte[] renamed = [.. Module];
        renamed[^3] = 103;
        Assert.Equal(4, new HashSet<string?>
        {
            IdOf(Module, "interop", "1.0"), IdOf(renamed, "interop", "1.0"), IdOf(Module, "other", "1.0"), IdOf(Module, "interop", "1.1"),
        }.Count);
    }

    [Fact]
    public void AnEarlierIdIsReplaced()
    {
        var path = Write("module.wasm", Module);
        var writer = new ModuleInterfaceSectionWriter(new WasmFunctionImportReader());
        writer.Write(path, new(Write("interop.json", "first"u8.ToArray()), "1.0"));
        var length = new FileInfo(path).Length;
        writer.Write(path, new(Write("interop.json", "second"u8.ToArray()), "1.0"));
        Assert.Equal(length, new FileInfo(path).Length);
        Assert.Equal(IdOf(Module, "second", "1.0"), new ModuleInterfaceSectionReader().Read(File.ReadAllBytes(path)));
    }

    [Fact]
    public void AModuleWithTypesTheReaderDoesNotKnowHasAnIdToo()
    {
        // (type (struct))
        Assert.NotNull(IdOf([0, 97, 115, 109, 1, 0, 0, 0, 1, 3, 1, 0x5F, 0], "interop", "1.0"));
    }

    [Fact]
    public void AModuleWithoutTheSectionHasNoId()
    {
        var reader = new ModuleInterfaceSectionReader();
        Assert.Null(reader.Read(Module));
        Assert.Null(reader.Read([.. Module, 0, 2, 1, 120]));
        Assert.Throws<ArgumentNullException>("module", () => reader.Read(null!));
        Assert.Throws<CompilerException>(() => reader.Read([1, 2, 3]));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var writer = new ModuleInterfaceSectionWriter(new WasmFunctionImportReader());
        Assert.Throws<ArgumentNullException>("imports", () => new ModuleInterfaceSectionWriter(null!));
        Assert.Throws<ArgumentException>("modulePath", () => writer.Write(" ", new("interop.json", "1.0")));
        Assert.Throws<ArgumentNullException>("host", () => writer.Write("module.wasm", null!));
    }

    private string? IdOf(byte[] module, string interop, string version)
    {
        var path = Write("module.wasm", module);
        new ModuleInterfaceSectionWriter(new WasmFunctionImportReader())
            .Write(path, new(Write("interop.json", System.Text.Encoding.UTF8.GetBytes(interop)), version));
        return new ModuleInterfaceSectionReader().Read(File.ReadAllBytes(path));
    }

    private string Write(string name, byte[] contents)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllBytes(path, contents);
        return path;
    }
}
