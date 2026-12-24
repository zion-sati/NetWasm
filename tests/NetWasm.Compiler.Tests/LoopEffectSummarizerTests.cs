// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

// A loop's blocks are quiet when none of their instructions has an effect by the classifier the caller gives, and the
// summary stops at the first that has one; a static field read needs its type initialized when the type has an initializer.
public sealed class LoopEffectSummarizerTests
{
    [Fact]
    public void BlocksWithoutEffectsAreQuiet()
    {
        var (method, loop) = Loop(static inner => inner.Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop));
        var effects = new Effects();

        var summary = Summarizer().Summarize(method, effects, LoopFixture.Stacks(method), loop.Blocks);

        Assert.True(summary.Quiet);
        Assert.Empty(summary.Owners);
        Assert.Equal(loop.Blocks.Sum(block => method.Graph.Blocks[block].Instructions.Length), effects.Classified.Count);
    }

    [Fact]
    public void FirstInstructionWithAnEffectEndsTheSummary()
    {
        var (method, loop) = Loop(static inner => inner.Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop));
        var pop = LoopFixture.IndexOf(method.Body, CilOperation.Pop);
        var block = loop.Blocks.Single(block => method.Indices(block).Contains(pop));
        var effects = new Effects((pop, InstructionEffect.Observable));

        var summary = Summarizer().Summarize(method, effects, LoopFixture.Stacks(method), [block]);

        Assert.False(summary.Quiet);
        Assert.Equal(pop, effects.Classified[^1]);
        Assert.Equal(Enumerable.Range(method.BlockStarts[block], pop - method.BlockStarts[block] + 1), effects.Classified);
    }

    [Fact]
    public void StaticReadOfATypeWithAnInitializerNeedsIt()
    {
        var (method, loop) = Loop(static inner => inner.Op(CilOperation.LoadStaticField, new CilOperand.Entity(LoopFixture.InitializedField))
            .Op(CilOperation.Pop));
        var read = LoopFixture.IndexOf(method.Body, CilOperation.LoadStaticField);

        var summary = Summarizer()
            .Summarize(method, new Effects((read, InstructionEffect.StaticFieldRead)), LoopFixture.Stacks(method), loop.Blocks);

        Assert.True(summary.Quiet);
        var owner = new StaticFieldOwnerReader(new LoopFixture.Program()).Read(method.Body.Instructions[read]);
        Assert.Equal([owner.InitializationKey], summary.Owners);
    }

    [Fact]
    public void StaticReadOfATypeWithoutAnInitializerNeedsNothing()
    {
        var (method, loop) = Loop(static inner => inner.Op(CilOperation.LoadStaticField, new CilOperand.Entity(LoopFixture.PlainField))
            .Op(CilOperation.Pop));
        var read = LoopFixture.IndexOf(method.Body, CilOperation.LoadStaticField);

        var summary = Summarizer()
            .Summarize(method, new Effects((read, InstructionEffect.StaticFieldRead)), LoopFixture.Stacks(method), loop.Blocks);

        Assert.True(summary.Quiet);
        Assert.Empty(summary.Owners);
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var (method, loop) = Loop(static inner => inner);
        var stacks = LoopFixture.Stacks(method);
        var summarizer = Summarizer();
        var effects = new Effects();

        Assert.Throws<ArgumentNullException>(() => summarizer.Summarize(null!, effects, stacks, loop.Blocks));
        Assert.Throws<ArgumentNullException>(() => summarizer.Summarize(method, null!, stacks, loop.Blocks));
        Assert.Throws<ArgumentNullException>(() => summarizer.Summarize(method, effects, null!, loop.Blocks));
        Assert.Throws<ArgumentNullException>(() => summarizer.Summarize(method, effects, stacks, null!));
        var program = new LoopFixture.Program();
        Assert.Throws<ArgumentNullException>(() => new LoopEffectSummarizer(null!, program, new StaticFieldOwnerReader(program)));
        Assert.Throws<ArgumentNullException>(() => new LoopEffectSummarizer(program, null!, new StaticFieldOwnerReader(program)));
        Assert.Throws<ArgumentNullException>(() => new LoopEffectSummarizer(program, program, null!));
    }

    private static (LoopMethod Method, NaturalLoop Loop) Loop(Func<CilBuilder, CilBuilder> body)
    {
        var method = LoopFixture.Method(LoopFixture.Body(new CilBuilder().Loop(0, body).Op(CilOperation.LoadInt32, 0).Return()));
        return (method, LoopFixture.Loop(method));
    }

    private static LoopEffectSummarizer Summarizer()
    {
        var program = new LoopFixture.Program();
        return new(program, program, new StaticFieldOwnerReader(program));
    }

    // Each instruction has no effect unless given one; records the instructions it was asked about, in order.
    private sealed class Effects(params (int Index, InstructionEffect Effect)[] effects) : IInstructionEffectClassifier
    {
        public List<int> Classified { get; } = [];

        public InstructionEffect Classify(ImmutableArray<CilInstruction> instructions, StackDictionary entryStacks, int index, int blockStart)
        {
            Classified.Add(index);
            return effects.Where(effect => effect.Index == index).Select(static effect => effect.Effect).FirstOrDefault(InstructionEffect.None);
        }
    }
}
