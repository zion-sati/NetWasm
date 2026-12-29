// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class LoopCalleeInliningWriterTests
{
    private const int Imports = 3;
    private const byte Nop = 0x01;
    private const byte Unreachable = 0x00;
    private const byte End = 0x0B;

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var inner = new RecordingWriter();
        var operands = new WasmIndexOperandScanner();
        var graphs = new InliningGraphReader(operands);
        var instructions = new WasmInstructionCounter();
        var loops = new WasmLoopCounter();
        var regions = new WasmProtectedRegionScanner();
        var throwPaths = new WasmThrowPathCallScanner();
        Assert.Throws<ArgumentNullException>("inner", () => new LoopCalleeInliningWriter(null!, graphs, operands, instructions, loops, regions, throwPaths));
        Assert.Throws<ArgumentNullException>("graphs", () => new LoopCalleeInliningWriter(inner, null!, operands, instructions, loops, regions, throwPaths));
        Assert.Throws<ArgumentNullException>("operands", () => new LoopCalleeInliningWriter(inner, graphs, null!, instructions, loops, regions, throwPaths));
        Assert.Throws<ArgumentNullException>("instructions", () => new LoopCalleeInliningWriter(inner, graphs, operands, null!, loops, regions, throwPaths));
        Assert.Throws<ArgumentNullException>("loops", () => new LoopCalleeInliningWriter(inner, graphs, operands, instructions, null!, regions, throwPaths));
        Assert.Throws<ArgumentNullException>("regions", () => new LoopCalleeInliningWriter(inner, graphs, operands, instructions, loops, null!, throwPaths));
        Assert.Throws<ArgumentNullException>("throwPaths", () => new LoopCalleeInliningWriter(inner, graphs, operands, instructions, loops, regions, null!));
        var writer = Writer(inner);
        var output = new WasmBinaryWriter(new WasmBinaryBuffer());
        Assert.Throws<ArgumentNullException>("output", () => writer.Write(null!, [], Imports));
        Assert.Throws<ArgumentNullException>("functions", () => writer.Write(output, null!, Imports));
        Assert.Throws<ArgumentOutOfRangeException>("functionImportCount", () => writer.Write(output, [], -1));
    }

    [Fact]
    public void AFunctionThatCallsOnlyOnItsWayToAThrowIsInlinedWhereALoopCallsIt()
    {
        // 0's loop calls an import and 1, which calls 2 and throws, or returns; 2 has no other caller.
        var written = Write(Body(Loop([.. Call(-1), .. Call(1)])), Checked(Call(2)), Body(Nop));

        Assert.Equal([false, true, false], written.Select(function => function.IsAggressiveInlining));
        Assert.Equal([false, false, true], written.Select(function => function.IsNoInlining));
    }

    [Fact]
    public void AMethodOthersCallTooIsNotKeptACall()
    {
        // 3 calls 2 as well, and an import has no body to keep out.
        var written = Write(Body(Loop(Call(1))), Checked([.. Call(2), .. Call(-1)]), Body(Nop), Body(Call(2)));

        Assert.Equal([false, true, false, false], written.Select(function => function.IsAggressiveInlining));
        Assert.All(written, function => Assert.False(function.IsNoInlining));
    }

    [Fact]
    public void AFunctionIsInlinedUpToTheLimit()
    {
        var atTheLimit = Checked(Call(2));
        while (new WasmInstructionCounter().Count(atTheLimit) < LoopCalleeInliningWriter.InstructionLimit)
            atTheLimit = [atTheLimit[0], Nop, .. atTheLimit[1..]];
        byte[] overTheLimit = [atTheLimit[0], Nop, .. atTheLimit[1..]];
        Assert.Equal(LoopCalleeInliningWriter.InstructionLimit, new WasmInstructionCounter().Count(atTheLimit));

        Assert.True(Write(Body(Loop(Call(1))), atTheLimit, Body(Nop))[1].IsAggressiveInlining);
        AssertUntouched(Body(Loop(Call(1))), overTheLimit, Body(Nop));
    }

    [Fact]
    public void AFunctionNoLoopGoesOnFromIsLeftAsItIs()
    {
        // Called outside loops, and called in a loop that throws after it.
        AssertUntouched(Body(Call(1)), Checked(Call(2)), Body(Nop));
        AssertUntouched(Body(Loop([.. Call(1), Unreachable])), Checked(Call(2)), Body(Nop));
        // Called by both: the loop that goes on decides.
        Assert.True(Write(Body(Loop([.. Call(1), Unreachable])), Checked(Call(2)), Body(Nop), Body(Loop(Call(1))))[1].IsAggressiveInlining);
    }

    [Fact]
    public void AFunctionThatCallsWhereItGoesOnIsLeftAsItIs()
    {
        // A call beside the throwing one, directly, through a table and through a reference.
        AssertUntouched(Body(Loop(Call(1))), Checked(Call(2), after: Call(3)), Body(Nop), Body(Nop));
        AssertUntouched(Body(Loop(Call(1))), Checked(Call(2), after: [0x11, 0x00, 0x00]), Body(Nop));
        AssertUntouched(Body(Loop(Call(1))), Checked(Call(2), after: [0x13, 0x00, 0x00]), Body(Nop));
        AssertUntouched(Body(Loop(Call(1))), Checked(Call(2), after: [0x14, 0x00]), Body(Nop));
        AssertUntouched(Body(Loop(Call(1))), Checked(Call(2), after: [0x15, 0x00]), Body(Nop));
        // Taking another function as a value calls nothing.
        Assert.True(Write(Body(Loop(Call(1))), Checked(Call(2), after: [0xD2, Imports + 3, 0x1A]), Body(Nop), Body(Nop))[1].IsAggressiveInlining);
    }

    [Fact]
    public void AFunctionWithoutCallsIsLeftToBinaryen() =>
        AssertUntouched(Body(Loop(Call(1))), Checked([]));

    [Fact]
    public void AFunctionWithALoopOrAProtectedRegionIsLeftAsItIs()
    {
        AssertUntouched(Body(Loop(Call(1))), Checked(Call(2), after: Loop([Nop])), Body(Nop));
        AssertUntouched(Body(Loop(Call(1))), Checked(Call(2), after: [0x1F, 0x40, 0x00, Nop, End]), Body(Nop));
    }

    [Fact]
    public void AFunctionWithAHintOfItsOwnKeepsIt()
    {
        var functions = Functions(Body([.. Loop(Call(1)), .. Loop(Call(2))]), Checked(Call(3)), Checked(Call(3)), Body(Nop));
        functions[1] = functions[1] with { IsNoInlining = true };
        functions[2] = functions[2] with { IsAggressiveInlining = true };

        Assert.Same(functions, Write(functions));
    }

    private static void AssertUntouched(params byte[][] bodies)
    {
        var functions = Functions(bodies);
        Assert.Same(functions, Write(functions));
    }

    private static LoopCalleeInliningWriter Writer(IFunctionInlineAnnotationWriter inner)
    {
        var operands = new WasmIndexOperandScanner();
        return new(inner, new InliningGraphReader(operands), operands, new WasmInstructionCounter(), new WasmLoopCounter(),
            new WasmProtectedRegionScanner(), new WasmThrowPathCallScanner());
    }

    private static List<WasmFunctionDefinition> Functions(params byte[][] bodies) =>
        [.. bodies.Select((body, index) => new WasmFunctionDefinition($"f{index}", WasmFunctionType.Create(CliValueKind.Void), body))];

    private static IReadOnlyList<WasmFunctionDefinition> Write(params byte[][] bodies) => Write(Functions(bodies));

    private static IReadOnlyList<WasmFunctionDefinition> Write(IReadOnlyList<WasmFunctionDefinition> functions)
    {
        var inner = new RecordingWriter();
        Writer(inner).Write(new WasmBinaryWriter(new WasmBinaryBuffer()), functions, Imports);
        return inner.Functions!;
    }

    // No locals, the code, end.
    private static byte[] Body(params byte[] code) => [0x00, .. code, End];

    private static byte[] Loop(params byte[] code) => [0x03, 0x40, .. code, End];

    // A call of a defined function, or with -1 of the last import.
    private static byte[] Call(int function) => [0x10, (byte)(Imports + function)];

    // if (0) { throwing; unreachable } after: calls something and throws, or goes on.
    private static byte[] Checked(byte[] throwing, byte[]? after = null) =>
        Body([0x41, 0x00, 0x04, 0x40, .. throwing, Unreachable, End, .. after ?? []]);

    private sealed class RecordingWriter : IFunctionInlineAnnotationWriter
    {
        public IReadOnlyList<WasmFunctionDefinition>? Functions { get; private set; }

        public void Write(IWasmBinaryWriter output, IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount) =>
            Functions = functions;
    }
}
