// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using System.Collections.Immutable;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests;

// How the blocks run: from their entries, along their edges, and again when a join changes the stack a block starts with.
// In place of the rules, a constant pushes the kind its operand names.
public sealed class TypedStackValidatorTests
{
    private readonly Merger _merger = new();

    [Fact]
    public void ABlockRunsOnTheStackItsPredecessorLeaves()
    {
        var validated = Validate(2, I(0, CilOperation.Nop, Push(CliValueKind.I4)), I(1, CilOperation.Branch, new CilOperand.BranchTarget(2)),
            I(2, CilOperation.Nop, Push(CliValueKind.F8)), I(3, CilOperation.Return));

        Assert.Equal(["0: ", "1: I4"], Stacks(validated.EntryStacks));
        Assert.Equal(["0: ", "1: I4", "2: I4", "3: I4 F8"], Stacks(validated.InstructionEntryStacks));
        Assert.Equal(["0: I4", "1: I4 F8"], Stacks(validated.ExitStacks));
        Assert.Equal(2, validated.MaximumStackDepth);
        Assert.Empty(_merger.Asked);
    }

    [Fact]
    public void AStackDeeperThanTheMethodSaysIsInvalid() =>
        AssertDiagnostic(() => Validate(1, I(0, CilOperation.Nop, Push(CliValueKind.I4)), I(1, CilOperation.Nop, Push(CliValueKind.I4)),
            I(2, CilOperation.Return)), "evaluation stack exceeds maxstack");

    // Block 2 is reached with I4 from block 0 and with F8 on top of it from block 1; the merger answers for both.
    [Fact]
    public void AJoinThatChangesItsStackRunsAgain()
    {
        _merger.Merged = [CliValueKind.V128];

        var validated = Validate(2, Join);

        Assert.Equal("V128", string.Join(" ", validated.EntryStacks[2]));
        Assert.Equal("V128", string.Join(" ", validated.ExitStacks[2]));
        Assert.Equal(["I4 with I4 F8"], _merger.Asked);
        // Once per run of the block, but reported once.
        Assert.Equal([new(4, 0, CliValueKind.I4, CliValueKind.I8)], validated.ImplicitCoercions);
    }

    [Fact]
    public void AJoinThatKeepsItsStackDoesNot()
    {
        _merger.Merged = [CliValueKind.I4];

        Assert.Equal("I4", string.Join(" ", Validate(2, Join).EntryStacks[2]));
    }

    [Fact]
    public void AJoinOfStacksThatMayNotMeetIsInvalid() =>
        AssertDiagnostic(() => Validate(2, Join), "incompatible evaluation stack at merge into IL_0004");

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new TypedStackValidator(null!, new Rules(), _merger));
        Assert.Throws<ArgumentNullException>(() => new TypedStackValidator(new EntryStackFinder(), null!, _merger));
        Assert.Throws<ArgumentNullException>(() => new TypedStackValidator(new EntryStackFinder(), new Rules(), null!));
        Assert.Throws<ArgumentNullException>(() => new TypedStackValidator(new EntryStackFinder(), new Rules(), _merger).Validate(null!));
    }

    private static CilInstruction[] Join =>
    [
        I(0, CilOperation.Nop, Push(CliValueKind.I4)),
        I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
        I(2, CilOperation.Nop, Push(CliValueKind.F8)),
        I(3, CilOperation.Branch, new CilOperand.BranchTarget(4)),
        I(4, CilOperation.Return),
    ];

    private static CilOperand.Index Push(CliValueKind kind) => new((int)kind);

    private ValidatedControlFlowGraph Validate(int maxStack, params CilInstruction[] instructions) =>
        new TypedStackValidator(new EntryStackFinder(), new Rules(), _merger)
            .Validate(ControlFlowGraphBuilder.Build(Body(CliValueKind.Void, maxStack, [], instructions)));

    private static string[] Stacks(StackDictionary stacks) => [.. stacks.Select(stack => $"{stack.Key}: {string.Join(" ", stack.Value)}")];

    // A return coerces, so a run of its block shows.
    private sealed class Rules : IInstructionStackEffectApplier
    {
        public void Apply(EvaluationStack stack)
        {
            if (stack.Instruction.Operand is CilOperand.Index kind) stack.Push((CliValueKind)kind.Value);
            if (stack.Instruction.Operation == CilOperation.Return) stack.Coerce(0, CliValueKind.I4, CliValueKind.I8);
        }
    }

    private sealed class Merger : IStackMerger
    {
        public ImmutableArray<CliValueKind>? Merged { get; set; }

        public List<string> Asked { get; } = [];

        public ImmutableArray<CliValueKind>? Merge(ImmutableArray<CliValueKind> existing, ImmutableArray<CliValueKind> incoming)
        {
            Asked.Add($"{string.Join(" ", existing)} with {string.Join(" ", incoming)}");
            return Merged;
        }
    }
}
