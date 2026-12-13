// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class LoopNestInliningLimitWriterTests
{
    private const int Imports = 3;
    private const int Limit = (int)LoopNestInliningLimitWriter.CombinedInstructionLimit;

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var inner = new RecordingWriter();
        var graphs = new InliningGraphReader(new WasmIndexOperandScanner());
        var instructions = new WasmInstructionCounter();
        var loops = new WasmLoopCounter();
        var throwPaths = new WasmThrowPathCallScanner();
        Assert.Throws<ArgumentNullException>("inner", () => new LoopNestInliningLimitWriter(null!, graphs, instructions, loops, throwPaths));
        Assert.Throws<ArgumentNullException>("graphs", () => new LoopNestInliningLimitWriter(inner, null!, instructions, loops, throwPaths));
        Assert.Throws<ArgumentNullException>("instructions", () => new LoopNestInliningLimitWriter(inner, graphs, null!, loops, throwPaths));
        Assert.Throws<ArgumentNullException>("loops", () => new LoopNestInliningLimitWriter(inner, graphs, instructions, null!, throwPaths));
        Assert.Throws<ArgumentNullException>("throwPaths", () => new LoopNestInliningLimitWriter(inner, graphs, instructions, loops, null!));
        var writer = new LoopNestInliningLimitWriter(inner, graphs, instructions, loops, throwPaths);
        var output = new WasmBinaryWriter(new WasmBinaryBuffer());
        Assert.Throws<ArgumentNullException>("output", () => writer.Write(null!, [], Imports));
        Assert.Throws<ArgumentNullException>("functions", () => writer.Write(output, null!, Imports));
        Assert.Throws<ArgumentOutOfRangeException>("functionImportCount", () => writer.Write(output, [], -1));
    }

    [Fact]
    public void ALoopCallerKeepsItsLargestLoopCalleesAsCallsUntilTheRestFit()
    {
        // 0 has a loop and calls 1 to 3 once each, which have loops; without 1, the largest, the rest fit.
        var functions = Functions(
            Body(Limit / 2, loops: 1, calls: [1, 2, 3]),
            Body(Limit / 2, loops: 1), Body(Limit / 4, loops: 1), Body(Limit / 8, loops: 1));

        Assert.Equal([false, true, false, false], Write(functions).Select(function => function.IsNoInlining));
    }

    [Fact]
    public void ACallerAtTheLimitFits()
    {
        // 0 with 1 and 2 is half the limit over it; without 1, the first of the two equal callees, it is at the limit.
        var functions = Functions(Body(Limit / 2, loops: 1, calls: [1, 2]), Body(Limit / 2, loops: 1), Body(Limit / 2, loops: 1));

        Assert.Equal([false, true, false], Write(functions).Select(function => function.IsNoInlining));
    }

    [Fact]
    public void ACalleeWhoseLoopsWouldBeItsCallersOnlyOnesStaysInlined()
    {
        // 0 has no loop: 1's loops would be its only ones next to loop-free 2.
        var alone = Functions(Body(100, calls: [1, 2]), Body(Limit, loops: 2), Body(Limit));
        Assert.All(Write(alone), function => Assert.False(function.IsNoInlining));

        // With 2's loop beside them, 1 leaves and 2's loop is then 0's only one.
        var beside = Functions(Body(100, calls: [1, 2]), Body(Limit, loops: 2), Body(Limit / 2, loops: 1));
        Assert.Equal([false, true, false], Write(beside).Select(function => function.IsNoInlining));

        // Of three, the two largest leave; the last one's loops are then 0's only ones, so it stays though 0 is over.
        var three = Functions(Body(100, calls: [1, 2, 3]), Body(3 * Limit, loops: 1), Body(2 * Limit, loops: 1),
            Body(3 * Limit / 2, loops: 1));
        Assert.Equal([false, true, true, false], Write(three).Select(function => function.IsNoInlining));
    }

    [Fact]
    public void LoopFreeHintedAndSharedCalleesStayAsTheyAre()
    {
        // 1 has no loop, 2 is hinted to inline, 3 has a second caller (4): Binaryen inlines no 3 by one caller.
        var functions = Functions(
            Body(Limit, loops: 1, calls: [1, 2, 3]),
            Body(Limit), Body(Limit, loops: 1), Body(Limit, loops: 1), Body(10, calls: [3]));
        functions[2] = functions[2] with { IsAggressiveInlining = true };

        var written = Write(functions);

        Assert.All(written, function => Assert.False(function.IsNoInlining));
        Assert.True(written[2].IsAggressiveInlining);
    }

    [Fact]
    public void ACalleeBringsTheLoopsAndInstructionsInlinedIntoIt()
    {
        // 1 has no loop of its own but takes in 2's and fits with it; in 0, which has a loop, the two are over.
        var functions = Functions(
            Body(Limit / 2, loops: 1, calls: [1]),
            Body(Limit / 2, calls: [2]), Body(Limit / 4, loops: 1));

        Assert.Equal([false, true, false], Write(functions).Select(function => function.IsNoInlining));
    }

    [Fact]
    public void ACalleeCalledOnlyOnTheWayToAThrowBringsItsCallerNoLoops()
    {
        // 0 calls 1 and then traps: 1's loop runs only as 0 fails, so 0's own loop is its only one and 1 stays inlined.
        var throwing = Functions(Body(Limit / 2, loops: 1, calls: [1], callsThrow: true), Body(Limit, loops: 1));
        Assert.All(Write(throwing), function => Assert.False(function.IsNoInlining));

        var returning = Functions(Body(Limit / 2, loops: 1, calls: [1]), Body(Limit, loops: 1));
        Assert.Equal([false, true], Write(returning).Select(function => function.IsNoInlining));

        // 2's loop reaches 1 only through 1's throw path, so 1, a wrapper of 2 called from 0's loop, brings 0 none.
        var wrapped = Functions(Body(Limit / 2, loops: 1, calls: [1]), Body(50, calls: [2], callsThrow: true), Body(Limit, loops: 1));
        Assert.All(Write(wrapped), function => Assert.False(function.IsNoInlining));
    }

    [Fact]
    public void AModuleWithNothingToKeepIsWrittenAsItIs()
    {
        var functions = Functions(Body(100, loops: 1, calls: [1]), Body(100, loops: 1));
        var inner = new RecordingWriter();
        Writer(inner).Write(new WasmBinaryWriter(new WasmBinaryBuffer()), functions, Imports);

        Assert.Same(functions, inner.Functions);
    }

    private static LoopNestInliningLimitWriter Writer(IFunctionInlineAnnotationWriter inner) =>
        new(inner, new InliningGraphReader(new WasmIndexOperandScanner()), new WasmInstructionCounter(), new WasmLoopCounter(),
            new WasmThrowPathCallScanner());

    private static List<WasmFunctionDefinition> Functions(params byte[][] bodies) =>
        [.. bodies.Select((body, index) => new WasmFunctionDefinition($"f{index}", WasmFunctionType.Create(CliValueKind.Void), body))];

    private static IReadOnlyList<WasmFunctionDefinition> Write(IReadOnlyList<WasmFunctionDefinition> functions)
    {
        var inner = new RecordingWriter();
        Writer(inner).Write(new WasmBinaryWriter(new WasmBinaryBuffer()), functions, Imports);
        return inner.Functions!;
    }

    // No locals; the loops one after another, each empty; a call to each defined function in calls, then an unreachable
    // if they throw; nops until the body has the given instructions besides its ends; end.
    private static byte[] Body(int instructions, int loops = 0, int[]? calls = null, bool callsThrow = false)
    {
        var body = new List<byte> { 0x00 };
        for (var loop = 0; loop < loops; loop++) body.AddRange([0x03, 0x40, 0x0B]);
        foreach (var callee in calls ?? [])
        {
            body.Add(0x10);
            body.AddRange(Leb(Imports + callee));
        }
        if (callsThrow) body.Add(0x00);
        for (var nop = loops + (calls?.Length ?? 0) + (callsThrow ? 1 : 0); nop < instructions; nop++) body.Add(0x01);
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

    private sealed class RecordingWriter : IFunctionInlineAnnotationWriter
    {
        public IReadOnlyList<WasmFunctionDefinition>? Functions { get; private set; }

        public void Write(IWasmBinaryWriter output, IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount) =>
            Functions = functions;
    }
}
