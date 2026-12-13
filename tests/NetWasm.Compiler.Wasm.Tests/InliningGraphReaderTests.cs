// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class InliningGraphReaderTests
{
    private const int Imports = 2;

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>("scanner", () => new InliningGraphReader(null!));
        var reader = Reader();
        Assert.Throws<ArgumentNullException>("functions", () => reader.Read(null!, Imports));
        Assert.Throws<ArgumentOutOfRangeException>("functionImportCount", () => reader.Read(Functions(Body()), -1));
    }

    [Fact]
    public void ListsEachFunctionAfterTheCalleesItInlines()
    {
        // 0 calls 1, which calls 2; 3 calls nothing.
        var graph = Reader().Read(Functions(Body(calls: [1]), Body(calls: [2]), Body(), Body()), Imports);

        Assert.Equal([2, 1, 0, 3], graph.CalleesFirst.Select(node => node.Function));
        Assert.Equal([[], [2], [1], []], graph.CalleesFirst.Select(node => node.Inlined.ToArray()));
        Assert.Equal([false, true, true, false], graph.SingleCaller);
    }

    [Fact]
    public void FunctionsBinaryenKeepsAsCallsAreNotInlined()
    {
        // 1 has two callers, 2 is a ref.func, 3 is hinted never to inline, 0 calls an import and itself, and global 1
        // and function index 9 are not defined functions.
        var functions = Functions(
            Body(calls: [1, 2, 3, 0, -1, 7], references: [2], globals: [1]), Body(), Body(), Body(), Body(calls: [1]));
        functions[3] = functions[3] with { IsNoInlining = true };

        var graph = Reader().Read(functions, Imports);

        Assert.All(graph.CalleesFirst, node => Assert.Empty(node.Inlined));
        Assert.Equal([true, false, false, false, false], graph.SingleCaller);
    }

    [Fact]
    public void AHintedFunctionIsInlinedAtEachCall()
    {
        var functions = Functions(Body(calls: [1, 1]), Body());
        functions[1] = functions[1] with { IsAggressiveInlining = true };

        var graph = Reader().Read(functions, Imports);

        Assert.Equal([1, 1], graph.CalleesFirst.Single(node => node.Function == 0).Inlined);
        Assert.Equal([false, false], graph.SingleCaller);
    }

    [Fact]
    public void ACallBackToAFunctionStillBeingVisitedIsLeftOut()
    {
        // 0 and 1 call each other once: 1 is listed first, without 0.
        var graph = Reader().Read(Functions(Body(calls: [1]), Body(calls: [0])), Imports);

        Assert.Equal([1, 0], graph.CalleesFirst.Select(node => node.Function));
        Assert.Equal([[], [1]], graph.CalleesFirst.Select(node => node.Inlined.ToArray()));
    }

    private static InliningGraphReader Reader() => new(new WasmIndexOperandScanner());

    private static List<WasmFunctionDefinition> Functions(params byte[][] bodies) =>
        [.. bodies.Select((body, index) => new WasmFunctionDefinition($"f{index}", WasmFunctionType.Create(CliValueKind.Void), body))];

    // No locals; a call to each defined function in calls (-1 calls import 0), a ref.func of each in references, a
    // global.get of each in globals, each result dropped, then end.
    private static byte[] Body(int[]? calls = null, int[]? references = null, int[]? globals = null)
    {
        var body = new List<byte> { 0x00 };
        foreach (var callee in calls ?? [])
        {
            body.Add(0x10);
            body.AddRange(Leb(callee < 0 ? 0 : Imports + callee));
        }
        foreach (var callee in references ?? [])
        {
            body.Add(0xD2);
            body.AddRange(Leb(Imports + callee));
            body.Add(0x1A);
        }
        foreach (var global in globals ?? [])
        {
            body.Add(0x23);
            body.AddRange(Leb(global));
            body.Add(0x1A);
        }
        body.Add(0x0B);
        return [.. body];
    }

    private static IEnumerable<byte> Leb(int value)
    {
        do
        {
            var next = (byte)(value & 0x7F);
            value >>= 7;
            yield return value == 0 ? next : (byte)(next | 0x80);
        }
        while (value != 0);
    }
}
