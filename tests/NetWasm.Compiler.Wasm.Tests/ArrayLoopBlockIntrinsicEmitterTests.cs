// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Tests.Evaluation;

namespace NetWasm.Compiler.Wasm.Tests;

// The fill and copy an array loop becomes, run over arrays of every element width and both array data layouts.
public sealed class ArrayLoopBlockIntrinsicEmitterTests
{
    private const int First = 512;
    private const int Second = 4096;
    private const int Length = 90;

    public static TheoryData<WasmTarget, bool, string, int> Elements()
    {
        var data = new TheoryData<WasmTarget, bool, string, int>();
        foreach (var target in (WasmTarget[])[WasmTarget.Wasm32, WasmTarget.Wasm64])
        {
            foreach (var inline in (bool[])[false, true])
            {
                data.Add(target, inline, "u1", 1);
                data.Add(target, inline, "i2", 2);
                data.Add(target, inline, "i4", 4);
                data.Add(target, inline, "i8", 8);
                data.Add(target, inline, "f4", 4);
                data.Add(target, inline, "f8", 8);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Elements))]
    public void FillsTheElementsFromStartToEnd(WasmTarget target, bool inline, string element, int size)
    {
        foreach (var (start, end) in ((int, int)[])[(0, Length), (3, 4), (3, 5), (3, 8), (3, 12), (3, 21), (3, 40), (5, 5), (7, 2)])
        {
            var run = Fill(target, inline, element, size, start, end, RuntimeIntrinsic.ArrayLoopFill, First, out var result);

            Assert.Equal(Math.Max(start, end), result);
            AssertFilled(run, target, size, start, end);
        }
    }

    // The loop ends at the array's length, where the loop itself throws for the element past it, or at once.
    [Theory]
    [InlineData(80, 100, Length)]
    [InlineData(-1, 4, -1)]
    [InlineData(95, 100, 95)]
    public void FillStopsAtTheArraysLength(int start, int end, int expected)
    {
        var run = Fill(WasmTarget.Wasm32, inline: false, "i4", 4, start, end, RuntimeIntrinsic.ArrayLoopFill, First, out var result);

        Assert.Equal(expected, result);
        AssertFilled(run, WasmTarget.Wasm32, 4, start, expected);
    }

    [Fact]
    public void FillOfANullArrayDoesNothing()
    {
        var run = Fill(WasmTarget.Wasm64, inline: false, "i4", 4, 2, 6, RuntimeIntrinsic.ArrayLoopFill, 0, out var result);

        Assert.Equal(2, result);
        AssertFilled(run, WasmTarget.Wasm64, 4, 0, 0);
    }

    // The checks were proved needless, so the code reads neither the array's length nor whether it is null.
    [Fact]
    public void FillInBoundsTrustsItsRange()
    {
        var run = Fill(WasmTarget.Wasm32, inline: true, "i2", 2, 1, Length, RuntimeIntrinsic.ArrayLoopFillInBounds, First,
            out var result, storedLength: 0);

        Assert.Equal(Length, result);
        AssertFilled(run, WasmTarget.Wasm32, 2, 1, Length);
    }

    [Theory]
    [MemberData(nameof(Elements))]
    public void CopiesTheElementsFromStartToEnd(WasmTarget target, bool inline, string element, int size)
    {
        foreach (var (start, end) in ((int, int)[])[(0, Length), (3, 4), (3, 5), (3, 8), (3, 12), (3, 21), (3, 40), (5, 5)])
        {
            var run = Copy(target, inline, element, size, start, end, RuntimeIntrinsic.ArrayLoopCopy, First, Second, Length, out var result);

            Assert.Equal(end, result);
            AssertCopied(run, target, size, start, end);
        }
    }

    [Theory]
    [InlineData(First, Second, 20, 20)]
    [InlineData(0, Second, Length, 4)]
    [InlineData(First, 0, Length, 4)]
    public void CopyStopsAtTheShorterArrayOrANull(int destination, int source, int sourceLength, int expected)
    {
        var run = Copy(WasmTarget.Wasm64, inline: false, "i4", 4, 4, 60, RuntimeIntrinsic.ArrayLoopCopy, destination, source,
            sourceLength, out var result);

        Assert.Equal(expected, result);
        AssertCopied(run, WasmTarget.Wasm64, 4, 4, expected);
    }

    [Fact]
    public void CopyInBoundsTrustsItsRange()
    {
        var run = Copy(WasmTarget.Wasm32, inline: false, "i8", 8, 2, 9, RuntimeIntrinsic.ArrayLoopCopyInBounds, First, Second, 0,
            out var result);

        Assert.Equal(9, result);
        AssertCopied(run, WasmTarget.Wasm32, 8, 2, 9);
    }

    private static WasmEvaluator Fill(WasmTarget target, bool inline, string element, int size, int start, int end,
        RuntimeIntrinsic intrinsic, int array, out int result, int storedLength = Length)
    {
        var layout = new RecordingLayoutProvider(WasmTargetLayout.For(target), size);
        var type = Element(element);
        var request = Request(intrinsic, target, inline, type,
            [CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.I4, type.StackKind]);
        var writer = new EmitterTestSupport.RecordingInstructionWriter();

        new ArrayLoopFillIntrinsicEmitter(layout, layout).Emit(request, writer);

        var run = new WasmEvaluator(writer.ToInstructions());
        WriteArray(run, layout, First, storedLength);
        run.SetAddress(request.Local(0, CliValueKind.ManagedReference), array);
        run.SetI32(request.Local(1, CliValueKind.I4), start);
        run.SetI32(request.Local(2, CliValueKind.I4), end);
        run.Locals[request.Local(3, type.StackKind)] = 0x8877665544332211 & ((UInt128.One << (size * 8)) - 1);
        run.Run();
        result = run.I32(request.Local(0, CliValueKind.I4));
        return run;
    }

    private static WasmEvaluator Copy(WasmTarget target, bool inline, string element, int size, int start, int end,
        RuntimeIntrinsic intrinsic, int destination, int source, int sourceLength, out int result)
    {
        var layout = new RecordingLayoutProvider(WasmTargetLayout.For(target), size);
        var request = Request(intrinsic, target, inline, Element(element),
            [CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.I4]);
        var writer = new EmitterTestSupport.RecordingInstructionWriter();

        new ArrayLoopCopyIntrinsicEmitter(layout, layout).Emit(request, writer);

        var run = new WasmEvaluator(writer.ToInstructions());
        WriteArray(run, layout, First, intrinsic == RuntimeIntrinsic.ArrayLoopCopy ? Length : 0);
        WriteArray(run, layout, Second, sourceLength);
        for (var index = 0; index < Length * size; index++) run.Memory[Data(target, Second) + index] = SourceByte(index);
        run.SetAddress(request.Local(0, CliValueKind.ManagedReference), destination);
        run.SetAddress(request.Local(1, CliValueKind.ManagedReference), source);
        run.SetI32(request.Local(2, CliValueKind.I4), start);
        run.SetI32(request.Local(3, CliValueKind.I4), end);
        run.Run();
        result = run.I32(request.Local(0, CliValueKind.I4));
        return run;
    }

    private static void AssertFilled(WasmEvaluator run, WasmTarget target, int size, int start, int end) =>
        AssertElements(run, target, size, start, end, index => (byte)(0x11 * (index % size + 1)));

    private static void AssertCopied(WasmEvaluator run, WasmTarget target, int size, int start, int end) =>
        AssertElements(run, target, size, start, end, SourceByte);

    // The elements from start to end hold the written bytes; those around them are untouched.
    private static void AssertElements(WasmEvaluator run, WasmTarget target, int size, int start, int end, Func<int, byte> written)
    {
        var expected = new byte[(Length + 4) * size];
        for (var index = Math.Max(start, 0) * size; index < end * size; index++) expected[index] = written(index);
        Assert.Equal(expected, run.Memory.AsSpan(Data(target, First), expected.Length).ToArray());
    }

    private static byte SourceByte(int index) => (byte)(index * 7 + 1);

    private static void WriteArray(WasmEvaluator run, RecordingLayoutProvider layout, int array, int length)
    {
        run.Write32(array + layout.ArrayLengthOffset, length);
        run.Write32(array + layout.ArrayDataPointerOffset, array + layout.Target.ArrayInlineDataOffset);
    }

    private static int Data(WasmTarget target, int array) => array + WasmTargetLayout.For(target).ArrayInlineDataOffset;

    private static CliTypeIdentity Element(string name) => CliTypeIdentity.Primitive(name, name switch
    {
        "f4" => CliValueKind.F4,
        "f8" => CliValueKind.F8,
        "i8" => CliValueKind.I8,
        _ => CliValueKind.I4,
    });

    private static RuntimeIntrinsicEmissionRequest Request(RuntimeIntrinsic intrinsic, WasmTarget target, bool inline,
        CliTypeIdentity element, IEnumerable<CliValueKind> stack)
    {
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(intrinsic, stack, [element]);
        var instruction = request.Call.Instruction;
        return request with
        {
            Target = WasmTargetLayout.For(target),
            Call = request.Call with
            {
                Instruction = instruction with { Context = instruction.Context with { InlineArrayData = inline } },
            },
        };
    }
}
