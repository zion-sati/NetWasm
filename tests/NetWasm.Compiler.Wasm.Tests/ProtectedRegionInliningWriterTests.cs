// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ProtectedRegionInliningWriterTests
{
    private const int Imports = 3;

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var inner = new RecordingWriter();
        var graphs = new InliningGraphReader(new WasmIndexOperandScanner());
        var regions = new WasmProtectedRegionScanner();
        Assert.Throws<ArgumentNullException>("inner", () => new ProtectedRegionInliningWriter(null!, graphs, regions));
        Assert.Throws<ArgumentNullException>("graphs", () => new ProtectedRegionInliningWriter(inner, null!, regions));
        Assert.Throws<ArgumentNullException>("regions", () => new ProtectedRegionInliningWriter(inner, graphs, null!));
        var writer = new ProtectedRegionInliningWriter(inner, graphs, regions);
        var output = new WasmBinaryWriter(new WasmBinaryBuffer());
        Assert.Throws<ArgumentNullException>("output", () => writer.Write(null!, [], Imports));
        Assert.Throws<ArgumentNullException>("functions", () => writer.Write(output, null!, Imports));
        Assert.Throws<ArgumentOutOfRangeException>("functionImportCount", () => writer.Write(output, [], -1));
    }

    [Fact]
    public void ACalleeWithARegionStaysOutOfACallerWithNone()
    {
        // 0 dispatches to 1, which has a try_table, and 2, which has none: only 1 stays a call.
        var functions = Functions(Body(dispatch: [1, 2]), Body(region: true), Body());

        Assert.Equal([false, true, false], Write(functions).Select(function => function.IsNoInlining));
    }

    [Fact]
    public void ACallerWithARegionOfItsOwnTakesItsCalleesRegions()
    {
        var functions = Functions(Body(region: true, armCalls: [1]), Body(region: true));

        Assert.All(Write(functions), function => Assert.False(function.IsNoInlining));
    }

    [Fact]
    public void ACalleeCalledInTheCallersLoopStaysInlined()
    {
        // 0 calls 1 in a loop, where inlined its frame runs once for all the loop's calls.
        Assert.All(Write(Functions(Body(loopCalls: [1]), Body(region: true))), function => Assert.False(function.IsNoInlining));

        // Then 0 holds 1's region, so 2, called in another arm, joins it too.
        var functions = Functions(Body(armCalls: [2], loopCalls: [1]), Body(region: true), Body(region: true));
        Assert.All(Write(functions), function => Assert.False(function.IsNoInlining));
    }

    [Fact]
    public void ACalleeCalledOnEveryPathStaysInlined()
    {
        // 0 calls 1 outside its ifs, so each call of 0 runs 1's frame either way.
        Assert.All(Write(Functions(Body(calls: [1]), Body(region: true))), function => Assert.False(function.IsNoInlining));

        // Then 0 holds 1's region, so 2, called in an arm, joins it too.
        var functions = Functions(Body(calls: [1], armCalls: [2]), Body(region: true), Body(region: true));
        Assert.All(Write(functions), function => Assert.False(function.IsNoInlining));
    }

    [Fact]
    public void ACalleeInlinedInALoopMakesItsCallerHoldTheRegion()
    {
        // 1 inlines 2 in its loop, so 1 holds a region; 0 calls 1 in an arm outside loops, so 1 stays a call; 3 has a
        // second caller (4), so Binaryen inlines no 3 by one caller.
        var functions = Functions(Body(armCalls: [1, 3]), Body(loopCalls: [2]), Body(region: true), Body(region: true),
            Body(armCalls: [3]));

        Assert.Equal([false, true, false, false, false], Write(functions).Select(function => function.IsNoInlining));
    }

    [Fact]
    public void AHintedCalleeKeepsItsHintAndGivesItsCallerItsRegion()
    {
        // 1 is hinted to inline at each call and has a region, so 0 holds one and 2 joins it.
        var functions = Functions(Body(armCalls: [1, 2]), Body(region: true), Body(region: true));
        functions[1] = functions[1] with { IsAggressiveInlining = true };

        var written = Write(functions);

        Assert.All(written, function => Assert.False(function.IsNoInlining));
        Assert.True(written[1].IsAggressiveInlining);
    }

    [Fact]
    public void ARegionReachesTheCallerThroughACalleeInlinedIntoACallee()
    {
        // 1 has no region of its own and calls 2, which has one, in an arm outside its loops: 2 stays out of 1, and 1
        // then holds none, so it joins 0.
        var nested = Functions(Body(armCalls: [1]), Body(armCalls: [2]), Body(region: true));
        Assert.Equal([false, false, true], Write(nested).Select(function => function.IsNoInlining));
    }

    [Fact]
    public void AModuleWithNothingToKeepIsWrittenAsItIs()
    {
        var functions = Functions(Body(armCalls: [1]), Body());
        var inner = new RecordingWriter();
        Writer(inner).Write(new WasmBinaryWriter(new WasmBinaryBuffer()), functions, Imports);

        Assert.Same(functions, inner.Functions);
    }

    private static ProtectedRegionInliningWriter Writer(IFunctionInlineAnnotationWriter inner) =>
        new(inner, new InliningGraphReader(new WasmIndexOperandScanner()), new WasmProtectedRegionScanner());

    private static List<WasmFunctionDefinition> Functions(params byte[][] bodies) =>
        [.. bodies.Select((body, index) => new WasmFunctionDefinition($"f{index}", WasmFunctionType.Create(CliValueKind.Void), body))];

    private static IReadOnlyList<WasmFunctionDefinition> Write(IReadOnlyList<WasmFunctionDefinition> functions)
    {
        var inner = new RecordingWriter();
        Writer(inner).Write(new WasmBinaryWriter(new WasmBinaryBuffer()), functions, Imports);
        return inner.Functions!;
    }

    // No locals; a try_table around a nop if region; a call to each defined function in calls; an if over local 0
    // calling each in armCalls; an if over local 0 whose loop calls each in loopCalls; for dispatch, an if over local 0
    // calling the first in its then arm and the second in its else; end.
    private static byte[] Body(bool region = false, int[]? calls = null, int[]? armCalls = null, int[]? loopCalls = null,
        int[]? dispatch = null)
    {
        var body = new List<byte> { 0x00 };
        if (region) body.AddRange([0x1F, 0x40, 0x00, 0x01, 0x0B]);
        foreach (var callee in calls ?? []) body.AddRange(Call(callee));
        if (armCalls is not null)
        {
            body.AddRange([0x20, 0x00, 0x04, 0x40]);
            foreach (var callee in armCalls) body.AddRange(Call(callee));
            body.Add(0x0B);
        }
        if (loopCalls is not null)
        {
            body.AddRange([0x20, 0x00, 0x04, 0x40, 0x03, 0x40]);
            foreach (var callee in loopCalls) body.AddRange(Call(callee));
            body.AddRange([0x0B, 0x0B]);
        }
        if (dispatch is [var first, var second])
        {
            body.AddRange([0x20, 0x00, 0x04, 0x40]);
            body.AddRange(Call(first));
            body.Add(0x05);
            body.AddRange(Call(second));
            body.Add(0x0B);
        }
        body.Add(0x0B);
        return [.. body];
    }

    private static IEnumerable<byte> Call(int callee) => [0x10, (byte)(Imports + callee)];

    private sealed class RecordingWriter : IFunctionInlineAnnotationWriter
    {
        public IReadOnlyList<WasmFunctionDefinition>? Functions { get; private set; }

        public void Write(IWasmBinaryWriter output, IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount) =>
            Functions = functions;
    }
}
