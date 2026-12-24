// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.DeadValues;

namespace NetWasm.Compiler.Tests.Analysis;

using static EffectFreeTestSupport;

// A body's direct calls to the methods its EffectFreeCallees names have no effect; every other instruction has what the
// inner classifier gives it.
public sealed class EffectFreeCallEffectClassifierTests
{
    private static readonly MethodInstanceModel Free = Method(1);
    private static readonly MethodInstanceModel Other = Method(2);

    [Fact]
    public void CallToANamedMethodHasNoEffect()
    {
        var inner = new Observable();
        var instructions = Instructions(Call(Free));

        Assert.Equal(InstructionEffect.None, Classifier(inner).Classify(instructions, Stacks(), 2, 0));
        Assert.Empty(inner.Asked);
    }

    [Fact]
    public void OtherInstructionsTakeTheInnerEffect()
    {
        var inner = new Observable();
        var instructions = Instructions(Call(Other));

        Assert.Equal(InstructionEffect.Observable, Classifier(inner).Classify(instructions, Stacks(), 2, 0));
        Assert.Equal(InstructionEffect.Observable, Classifier(inner).Classify(instructions, Stacks(), 0, 0));
        Assert.Equal([2, 0], inner.Asked);
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var inner = new Observable();
        Assert.Throws<ArgumentNullException>(() => new EffectFreeCallEffectClassifier(null!, new DirectCallReader(), []));
        Assert.Throws<ArgumentNullException>(() => new EffectFreeCallEffectClassifier(inner, null!, []));
        Assert.Throws<ArgumentNullException>(() => new EffectFreeCallEffectClassifier(inner, new DirectCallReader(), null!));
    }

    private static EffectFreeCallEffectClassifier Classifier(IInstructionEffectClassifier inner) =>
        new(inner, new DirectCallReader(), [Free.CanonicalName]);

    private static ImmutableArray<CilInstruction> Instructions(params (CilOperation Operation, CilOperand? Operand)[] calls) =>
        Body(Method(3), [Arg(0), Arg(1), .. calls, Op(CilOperation.Return)]).ControlFlow.Graph.MethodBody.Instructions;

    private static StackDictionary Stacks() => Body(Method(3), [Int(0), Op(CilOperation.Return)]).ControlFlow.InstructionEntryStacks;

    // Every instruction is observable; records the indices it was asked about, in order.
    private sealed class Observable : IInstructionEffectClassifier
    {
        public List<int> Asked { get; } = [];

        public InstructionEffect Classify(ImmutableArray<CilInstruction> instructions, StackDictionary entryStacks, int index, int blockStart)
        {
            Asked.Add(index);
            return InstructionEffect.Observable;
        }
    }
}
