// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Tests.Evaluation;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests;

// A ret of a pair returned in results, run: what is on the stack at the return, and that the frames are left once.
public sealed class StructReturnConventionTests
{
    private const int Ret = 12;
    private const int Source = 9;
    private const uint FrameExit = 50;
    private static readonly StructResultLocals Lanes = StructResultLocals.Sequential(20, [CliValueKind.I4, CliValueKind.I4]);

    // The fields are read before the frames are left, as the value may be in them.
    [Fact]
    public void AValueInMemoryIsReadBeforeItsFrameIsLeft()
    {
        var run = Run(Context(), asksSource: true, evaluator =>
        {
            evaluator.SetAddress(Source, 128);
            evaluator.Write32(128, 5);
            evaluator.Write32(132, 6);
        });

        Assert.Equal([5, 6], run);
    }

    [Fact]
    public void AnArgumentInPlaceIsReturnedFromItsParameters()
    {
        var context = Context() with
        {
            InPlaceFieldArguments = ImmutableDictionary<int, FieldArgument>.Empty.Add(1, PairArgument),
            ReturnedFieldArguments = ImmutableDictionary<int, int>.Empty.Add(Ret, 1),
        };

        Assert.Equal([7, 8], Run(context, asksSource: false, evaluator =>
        {
            evaluator.SetI32(PairArgument.FirstParameter, 7);
            evaluator.SetI32(PairArgument.FirstParameter + 1, 8);
        }));
    }

    // Only the returns the lanes hold come from them.
    [Theory]
    [InlineData(Ret, false)]
    [InlineData(Ret + 1, true)]
    public void ALocalInTheReturnLanesIsReturnedFromThem(int laneReturn, bool asksSource)
    {
        var context = Context() with { ReturnLanes = new([4], [], [laneReturn], PairShape, [], ImmutableDictionary<int, int>.Empty, ImmutableDictionary<int, int>.Empty, []) };

        Assert.Equal(asksSource ? [0, 0] : [1, 2], Run(context, asksSource, evaluator =>
        {
            evaluator.SetI32(20, 1);
            evaluator.SetI32(21, 2);
        }));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var convention = new FieldReturnConvention(PairShape, new Fields());
        var code = new RecordingInstructionWriter();
        Assert.Throws<ArgumentNullException>(() => convention.Emit(code, null!, () => 0, _ => { }));
        Assert.Throws<ArgumentNullException>(() => convention.Emit(code, new(Context(), Ret), null!, _ => { }));
        Assert.Throws<ArgumentNullException>(() => convention.Emit(code, new(Context(), Ret), () => 0, null!));
        Assert.Throws<ArgumentNullException>(() => new FieldResultConvention(null!, new Fields()));
        Assert.Throws<ArgumentNullException>(() => new FieldResultConvention(PairShape, null!));
        Assert.Throws<ArgumentNullException>(() => new ValueTypeResultConventionFactory(null!, new Fields()));
        Assert.Throws<ArgumentNullException>(() => new ValueTypeResultConventionFactory(new FieldArguments.PairShapes(), null!));
    }

    private static MethodEmissionContext Context() => CreateMethodEmissionContext(4) with { StructResultLocals = Lanes };

    private static int[] Run(MethodEmissionContext context, bool asksSource, Action<WasmEvaluator> prepare)
    {
        var code = new RecordingInstructionWriter();
        var asked = false;
        new FieldReturnConvention(PairShape, new Fields()).Emit(code, new(context, Ret), () =>
        {
            asked = true;
            return Source;
        }, writer => writer.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(FrameExit))));
        Assert.Equal(asksSource, asked);
        var exits = 0;
        var evaluator = new WasmEvaluator(code.ToInstructions())
        {
            Call = (function, run) =>
            {
                Assert.Equal(FrameExit, function);
                Assert.Empty(run.Stack);
                // Nothing in the frame may be read once it is left.
                run.Memory.AsSpan().Fill(0xCC);
                exits++;
            },
        };
        prepare(evaluator);

        evaluator.Run();

        Assert.True(evaluator.Returned);
        Assert.Equal(1, exits);
        return [.. evaluator.Stack.Reverse().Select(value => unchecked((int)(uint)value))];
    }

    // Loads each field from the address.
    private sealed class Fields : IStructResultEmitter
    {
        public void Emit(IWasmInstructionWriter code, StructResultShape shape, Action<IWasmInstructionWriter> emitAddress,
            VectorScratch? scratch = null)
        {
            foreach (var field in shape.Fields)
            {
                emitAddress(code);
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, (uint)field.Offset)));
            }
        }

        public void Emit(IWasmInstructionWriter code, StructResultShape shape, ImmutableArray<int> locals,
            Action<IWasmInstructionWriter> emitAddress, VectorScratch? scratch = null) => throw new NotSupportedException();
    }
}
