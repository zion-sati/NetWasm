// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.ModuleEncoding;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

public sealed class DefinedMemoryEncodingTests
{
    private static readonly WasmFunctionDefinition Function = new("run", WasmFunctionType.Create(CliValueKind.Void), [0, 0x0b]);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AModuleThatDefinesItsMemoryImportsNone(WasmTarget target)
    {
        var sections = Sections(Request(target) with { DefinedMemory = new(17) });

        // Types, functions, the memory, its export and the code.
        Assert.Equal([1, 3, 5, 7, 10], sections.Select(static section => section.Id));
        Assert.Equal([1, target == WasmTarget.Wasm64 ? (byte)4 : (byte)0, 17], sections[2].Content);
    }

    [Fact]
    public void ItsFunctionImportsAreCountedWithoutAMemory()
    {
        var sections = Sections(Request(WasmTarget.Wasm32) with
        {
            FunctionImports = [new("env", "now", WasmFunctionType.Create(CliValueKind.Void))],
            DefinedMemory = new(1),
        });

        Assert.Equal([1, 3, (byte)'e', (byte)'n', (byte)'v', 3, (byte)'n', (byte)'o', (byte)'w', 0, 0], Assert.Single(sections, static section => section.Id == 2).Content);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, new byte[] { 1, 0x7f, 1, 0x41, 0x80, 0x80, 0xc0, 0x00, 0x0b })]
    [InlineData(WasmTarget.Wasm64, new byte[] { 1, 0x7e, 1, 0x42, 0x80, 0x80, 0xc0, 0x00, 0x0b })]
    public void TheStackPointerIsAMutableAddress(WasmTarget target, byte[] expected)
    {
        var sections = Sections(Request(target) with { DefinedMemory = new(17, BarebonesMemory.StackSize) });

        Assert.Equal([1, 3, 5, 6, 7, 10], sections.Select(static section => section.Id));
        Assert.Equal(expected, sections[3].Content);
    }

    [Fact]
    public void ATableHoldsItsFunctionsAfterAnEmptyElement()
    {
        var called = WasmFunctionType.Create(CliValueKind.I4);
        var sections = Sections(Request(WasmTarget.Wasm32) with
        {
            DefinedMemory = new(1),
            StartFunction = 0,
            Table = new([called, Function.Type], [0, 0]),
        });

        Assert.Equal([1, 3, 4, 5, 7, 8, 9, 10], sections.Select(static section => section.Id));
        // The types it calls come first, and the function shares the second.
        Assert.Equal([2, 0x60, 0, 1, 0x7f, 0x60, 0, 0], sections[0].Content);
        Assert.Equal([1, 1], sections[1].Content);
        Assert.Equal([1, 0x70, 1, 3, 3], sections[2].Content);
        Assert.Equal([1, 0, 0x41, 1, 0x0b, 2, 0, 0], sections[6].Content);
    }

    // A pointer of a 64-bit program is its element's number, so the table is numbered in 64 bits.
    [Fact]
    public void ATableIsNumberedAsTheMemoryIs()
    {
        var sections = Sections(Request(WasmTarget.Wasm64) with { DefinedMemory = new(1), Table = new([Function.Type], [0]) });

        Assert.Equal([1, 0x70, 5, 2, 2], sections[2].Content);
        Assert.Equal([1, 0, 0x42, 1, 0x0b, 1, 0], sections[5].Content);
    }

    // A linked library defines the memory, the stack and the table, and the module fills its own elements of the table.
    [Theory]
    [InlineData(WasmTarget.Wasm32, new byte[] { 0x03, 0x7f, 0x01 }, new byte[] { 0x01, 0x70, 0x00, 0x02 })]
    [InlineData(WasmTarget.Wasm64, new byte[] { 0x03, 0x7e, 0x01 }, new byte[] { 0x01, 0x70, 0x04, 0x02 })]
    public void ASharedStackAndTableAreImported(WasmTarget target, byte[] stack, byte[] table)
    {
        byte[] Named(string name) => [1, (byte)'l', (byte)name.Length, .. System.Text.Encoding.ASCII.GetBytes(name)];
        var request = Request(target) with { MemoryImportModule = "l", MemoryImportName = "memory" };
        var memory = Sections(request)[1].Content[1..];
        var sharing = request with { SharedStorage = new("l", "stack", "table") };

        var shared = Sections(sharing with { Table = new([Function.Type], [0]) });

        Assert.Equal([1, 2, 3, 7, 9, 10], shared.Select(static section => section.Id));
        Assert.Equal([3, .. memory, .. Named("stack"), .. stack, .. Named("table"), .. table], shared[1].Content);
        Assert.Equal([2, .. memory, .. Named("stack"), .. stack], Sections(sharing)[1].Content);
    }

    [Fact]
    public void ATableNothingIsInHasNoElements()
    {
        var sections = Sections(Request(WasmTarget.Wasm32) with { DefinedMemory = new(1), Table = new([Function.Type], []) });

        Assert.Equal([1, 3, 4, 5, 7, 10], sections.Select(static section => section.Id));
        Assert.Equal([1, 0x70, 1, 1, 1], sections[2].Content);
    }

    [Fact]
    public void AStartFunctionFollowsTheExports()
    {
        var sections = Sections(Request(WasmTarget.Wasm32) with { DefinedMemory = new(1), StartFunction = 0, Exports = [new("run", 0)] });

        Assert.Equal([1, 3, 5, 7, 8, 10], sections.Select(static section => section.Id));
        Assert.Equal([0], sections[4].Content);
    }

    [Fact]
    public void AnImportedMemoryNeedsItsNames()
    {
        Assert.ThrowsAny<ArgumentException>(() => Sections(Request(WasmTarget.Wasm32)));
        Assert.ThrowsAny<ArgumentException>(() => Sections(Request(WasmTarget.Wasm32) with { MemoryImportModule = "env" }));
    }

    private static WasmModuleBuildRequest Request(WasmTarget target) =>
        new([], "", "", [Function], [], [], false, target, IncludeNameSection: false);

    private static List<(byte Id, byte[] Content)> Sections(WasmModuleBuildRequest request)
    {
        var module = WasmModuleBuilderFactory.Create().Build(request);
        var sections = new List<(byte, byte[])>();
        for (var offset = 8; offset < module.Length;)
        {
            var id = module[offset++];
            // Every section here is under 128 bytes, so its size is one byte.
            int size = module[offset++];
            Assert.InRange(size, 0, 127);
            sections.Add((id, module[offset..(offset + size)]));
            offset += size;
        }
        return sections;
    }
}
