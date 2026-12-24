// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// The walk over a range: each instruction's effect from a scripted reader that records the divisor it is given, and
// the divisor from the integer constant reader. An instruction's offset is its index.
public sealed class PureValueReaderTests
{
    private const CliValueKind I4 = CliValueKind.I4;
    private const CliValueKind I8 = CliValueKind.I8;

    // ldarg.0; ldc.i4 3; add: one int32 from an argument and a constant.
    [Fact]
    public void ARangeThatComputesOneValueGivesItsKind()
    {
        var effects = new ScriptedEffects();
        var reader = Reader(effects);

        Assert.Equal(I4, reader.Read(Body(Arg(0), Int(1, 3), Op(2, CilOperation.Add)), Stacks(3), 0, 3, 1));
        Assert.Null(reader.Read(Body(Arg(0), Int(1, 3), Op(2, CilOperation.Add)), Stacks(3), 0, 3, 2));
        Assert.Null(reader.Read(Body(Arg(0), Int(1, 3)), Stacks(2), 0, 2, 1));
    }

    // An empty range leaves nothing, which is what a caller asking for no values wants.
    [Fact]
    public void AnEmptyRangeLeavesNoValue()
    {
        var reader = Reader(new ScriptedEffects());

        Assert.Equal(CliValueKind.Unknown, reader.Read(Body(Arg(0)), Stacks(1), 0, 0, 0));
        Assert.Null(reader.Read(Body(Arg(0)), Stacks(1), 0, 0, 1));
    }

    // add consumes two values; with the range starting at it, they were computed before the range.
    [Fact]
    public void ARangeThatConsumesWhatWasThereBeforeIsNoValue() =>
        Assert.Null(Reader(new ScriptedEffects()).Read(Body(Arg(0), Arg(1), Op(2, CilOperation.Add)), Stacks(3), 2, 3, 1));

    [Fact]
    public void AnInstructionTheValidatorGaveNoStackOrNoNumberEndsTheWalk()
    {
        var reader = Reader(new ScriptedEffects());

        Assert.Null(reader.Read(Body(Arg(0), Int(1, 3), Op(2, CilOperation.Add)), Stacks(2), 0, 3, 1));
        Assert.Null(reader.Read(Body(Arg(0), Op(1, CilOperation.Call)), Stacks(2), 0, 2, 1));
    }

    // The divisor the effect reader is given at a division: the integer constant the instructions in range load just
    // before it, a positive 64-bit value for a negative one conv.u8 widens (conv.u8 is 64-bit on every target), none
    // for conv.u of a negative one (its width depends on the target's pointers) or a conversion that is no widening.
    [Theory]
    [InlineData(CilOperation.Nop, 10, 10L)]
    [InlineData(CilOperation.ConvertInt64, -3, -3L)]
    [InlineData(CilOperation.ConvertNativeInt, 4, 4L)]
    [InlineData(CilOperation.ConvertInt64Unsigned, 7, 7L)]
    [InlineData(CilOperation.ConvertInt64Unsigned, -1, 4294967295L)]
    [InlineData(CilOperation.ConvertNativeUInt, -2, null)]
    [InlineData(CilOperation.ConvertInt32, 5, null)]
    public void ADivisorIsTheConstantLoadedBeforeIt(CilOperation widening, int constant, long? expected)
    {
        var instructions = widening == CilOperation.Nop
            ? new[] { Arg(0), Int(1, constant), Op(2, CilOperation.Remainder) }
            : [Arg(0), Int(1, constant), Op(2, widening), Op(3, CilOperation.Remainder)];
        var effects = new ScriptedEffects();

        Reader(effects).Read(Body(instructions), Stacks(instructions.Length), 0, instructions.Length, 1);

        Assert.Equal(expected, effects.Divisors[instructions.Length - 1]);
    }

    // The effects here push without popping, so the walk reaches the division whatever comes before it in range.
    [Fact]
    public void ADivisorLoadedBeforeTheRangeOrNotAConstantIsUnknown()
    {
        var effects = new RecordingEffects();
        var reader = Reader(effects);

        reader.Read(Body(Arg(0), Long(1, long.MaxValue), Op(2, CilOperation.Remainder)), Stacks(3), 0, 3, 1);
        Assert.Equal(long.MaxValue, effects.Divisors[2]);
        // The load before the range start is not part of it, nor is the ldc.i4 a widening in range starts from.
        reader.Read(Body(Arg(0), Int(1, 3), Op(2, CilOperation.Remainder)), Stacks(3), 2, 3, 1);
        Assert.Null(effects.Divisors[2]);
        reader.Read(Body(Arg(0), Int(1, 3), Op(2, CilOperation.ConvertInt64), Op(3, CilOperation.Remainder)), Stacks(4), 2, 4, 1);
        Assert.Null(effects.Divisors[3]);
        // A widened argument, not a constant.
        reader.Read(Body(Arg(0), Arg(1), Op(2, CilOperation.ConvertInt64), Op(3, CilOperation.Remainder)), Stacks(4), 0, 4, 1);
        Assert.Null(effects.Divisors[3]);
    }

    // A range whose first instruction is the method's first asks for no constant before it.
    [Fact]
    public void TheFirstInstructionHasNoDivisor()
    {
        var effects = new ScriptedEffects();

        Assert.Null(Reader(effects).Read(Body(Op(0, CilOperation.Remainder), Arg(1)), Stacks(2), 0, 2, 1));
        Assert.Null(effects.Divisors[0]);
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new PureValueReader(null!, new IntegerConstantReader()));
        Assert.Throws<ArgumentNullException>(() => new PureValueReader(new ScriptedEffects(), null!));
        var reader = Reader(new ScriptedEffects());
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, Stacks(1), 0, 1, 1));
        Assert.Throws<ArgumentNullException>(() => reader.Read(Body(Arg(0)), null!, 0, 1, 1));
    }

    private static PureValueReader Reader(IPureInstructionEffectReader effects) => new(effects, new IntegerConstantReader());

    // Every instruction pushes an int32 and pops nothing; each divisor given is recorded by the instruction's offset.
    private sealed class RecordingEffects : IPureInstructionEffectReader
    {
        public Dictionary<int, long?> Divisors { get; } = [];

        public (int Pops, CliValueKind Result)? Read(
            CilMethodBody body,
            CilInstruction instruction,
            ImmutableArray<CliValueKind> entry,
            long? divisor)
        {
            Divisors[instruction.Offset] = divisor;
            return (0, I4);
        }
    }

    // Loads push an int32 and pop nothing, add and rem pop two, conversions pop one, a call is no number; each
    // divisor given is recorded by the instruction's offset.
    private sealed class ScriptedEffects : IPureInstructionEffectReader
    {
        public Dictionary<int, long?> Divisors { get; } = [];

        public (int Pops, CliValueKind Result)? Read(
            CilMethodBody body,
            CilInstruction instruction,
            ImmutableArray<CliValueKind> entry,
            long? divisor)
        {
            Divisors[instruction.Offset] = divisor;
            return instruction.Operation switch
            {
                CilOperation.LoadArgument or CilOperation.LoadInt32 => (0, I4),
                CilOperation.LoadInt64 => (0, I8),
                CilOperation.Add or CilOperation.Remainder => (2, I4),
                CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or
                    CilOperation.ConvertNativeUInt or CilOperation.ConvertInt32 => (1, I4),
                _ => null,
            };
        }
    }

    // Every instruction has an entry stack, empty, except past the first `count`.
    private static StackDictionary Stacks(int count) =>
        StackDictionary.From(Enumerable.Range(0, count).Select(offset => KeyValuePair.Create(offset, ImmutableArray<CliValueKind>.Empty)));

    private static CilInstruction Arg(int offset) => new(offset, offset + 1, CilOperation.LoadArgument, new CilOperand.Index(0));

    private static CilInstruction Int(int offset, int value) =>
        new(offset, offset + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Long(int offset, long value) =>
        new(offset, offset + 1, CilOperation.LoadInt64, new CilOperand.ConstantI8(value));

    private static CilInstruction Op(int offset, CilOperation operation) => new(offset, offset + 1, operation, new CilOperand.None());

    private static CilMethodBody Body(params CilInstruction[] instructions)
    {
        var assembly = new AssemblyIdentity("Values");
        var definition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Run", true,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.I4), 2);
        return new CilMethodBody(definition, 2, [], [.. instructions]);
    }
}
