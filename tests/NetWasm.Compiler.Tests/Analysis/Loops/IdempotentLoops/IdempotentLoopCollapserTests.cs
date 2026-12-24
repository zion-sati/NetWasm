// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

public sealed class IdempotentLoopCollapserTests
{
    private static readonly CilMethodBody Method = IdempotentLoopFixture.Counted(code => code.Op(CilOperation.InitializeBlock)).Body;
    private readonly Answers _answers = new();

    [Fact]
    public void ALoopEveryActorAcceptsLosesItsJumpAndTest()
    {
        var rewritten = Collapser().Rewrite(Method);

        Assert.Equal(Method.Instructions.Select((instruction, index) => index is 2 or 8 or 9 or 10
            ? instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() } : instruction), rewritten.Instructions);
        Assert.Equal(1, _answers.Validations);
    }

    [Theory]
    [InlineData("loop", 0)]
    [InlineData("entry", 0)]
    [InlineData("counter", 0)]
    [InlineData("effects", 1)]
    [InlineData("reads", 1)]
    [InlineData("writes", 1)]
    public void ALoopOneActorRefusesStays(string refused, int validations)
    {
        _answers.Refused = refused;

        Assert.Same(Method, Collapser().Rewrite(Method));
        Assert.Equal(validations, _answers.Validations);
    }

    [Fact]
    public void TheBodysStacksAreReadOnceForAllItsLoops()
    {
        _answers.Jumps = [2, 3];
        _answers.Refused = "writes";

        Collapser().Rewrite(Method);

        Assert.Equal(1, _answers.Validations);
    }

    [Fact]
    public void ABodyWithoutABlockWriteOrWithRegionsOrWhenDisabledStays()
    {
        var plain = IdempotentLoopFixture.Counted(code => code.Op(CilOperation.Nop)).Body;
        var guarded = Method with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] };

        Assert.Same(plain, Collapser().Rewrite(plain));
        Assert.Same(guarded, Collapser().Rewrite(guarded));
        Assert.Same(Method, Collapser(enabled: false).Rewrite(Method));
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>("body", () => Collapser().Rewrite(null!));

    private IdempotentLoopCollapser Collapser(bool enabled = true) =>
        new(new ControlFlowGraphBuilderFactory().Create(), _answers, _answers, _answers, _answers, _answers, _answers, _answers, _answers, enabled);

    private sealed class Answers : ITypedStackValidator, IBlockWriteOperandReader, IConstantCountedLoopReader, ILoopEntryDecider,
        ICounterUseDecider, IBlockWriteEffectReader, IRepeatedReadDecider, IRepeatedWriteDecider
    {
        private static readonly BlockWriteEffects Effects = new(new HashSet<int>(), new HashSet<int>(), new HashSet<int>());

        public string? Refused { get; set; }

        public int[] Jumps { get; set; } = [2];

        public int Validations { get; private set; }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            Validations++;
            return new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
        }

        BlockWriteOperands? IBlockWriteOperandReader.Read(CilInstruction instruction) =>
            instruction.Operation == CilOperation.InitializeBlock ? new(0, null) : null;

        public ConstantCountedLoop? Read(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, int jump)
        {
            Assert.Equal(instructions.Length, indices.Count);
            return Refused != "loop" && Jumps.Contains(jump) ? new(jump, 4, 8, 0) : null;
        }

        public bool IsEnteredOnlyFromAbove(ImmutableArray<CilInstruction> instructions, ConstantCountedLoop loop) => Refused != "entry";

        public bool IsUsedOnlyToCount(ImmutableArray<CilInstruction> instructions, ConstantCountedLoop loop) => Refused != "counter";

        BlockWriteEffects? IBlockWriteEffectReader.Read(StackSlotProducers producers, ConstantCountedLoop loop) =>
            Refused != "effects" ? Effects : null;

        public bool ReadsTheSame(CilMethodBody body, ConstantCountedLoop loop) => Refused != "reads";

        public bool WritesTheSame(CilMethodBody body, ConstantCountedLoop loop, BlockWriteEffects effects)
        {
            Assert.Same(Effects, effects);
            return Refused != "writes";
        }
    }
}
