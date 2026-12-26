// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static UnusedAllocationFixtures;

// The eliminator over fakes of its two passes: it repeats them until neither changes anything.
public sealed class UnusedAllocationEliminatorTests
{
    private readonly Stores _stores = new();
    private readonly Pushes _pushes = new();
    private readonly Constructions _constructions = new();
    private readonly Entries _entries = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new UnusedAllocationEliminator(
            missing == 0 ? null! : _stores, missing == 1 ? null! : _pushes, missing == 2 ? null! : _constructions,
            missing == 3 ? null! : _entries, enabled: true));

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => Eliminator(true).Rewrite(null!));

    [Fact]
    public void ADisabledRuleLeavesTheBodyAndAsksNothing()
    {
        var body = Body(I(CilOperation.Return));

        Assert.Same(body, Eliminator(false).Rewrite(body));
        Assert.Equal((0, 0, 0, 0), (_stores.Calls, _pushes.Calls, _constructions.Calls, _entries.Calls));
    }

    [Fact]
    public void PassesThatChangeNothingLeaveTheBody()
    {
        var body = Body(I(CilOperation.Return));

        Assert.Same(body, Eliminator(true).Rewrite(body));
        Assert.Equal((1, 1, 1, 1), (_stores.Calls, _pushes.Calls, _constructions.Calls, _entries.Calls));
        Assert.Same(_entries.Offsets, _pushes.AskedEntries);
    }

    // Each pass can expose the other's work, so they repeat until a whole round changes nothing.
    [Fact]
    public void ThePassesRepeatUntilNeitherChangesAnything()
    {
        var body = Body(I(CilOperation.LoadNull), I(CilOperation.Pop), I(CilOperation.Return));
        _stores.Answers.AddRange([true, false, false]);
        _pushes.Answers.AddRange([false, true, false]);

        var result = Eliminator(true).Rewrite(body);

        Assert.NotSame(body, result);
        Assert.Equal((3, 3), (_stores.Calls, _pushes.Calls));
        Assert.Equal(1, _entries.Calls);
    }

    [Fact]
    public void TheRewrittenInstructionsReplaceTheBodys()
    {
        var body = Body(I(CilOperation.LoadNull), I(CilOperation.Return));
        _pushes.Rewrite = static instructions => instructions[0] = instructions[0] with { Operation = CilOperation.Nop };
        _pushes.Answers.AddRange([true, false]);

        var result = Eliminator(true).Rewrite(body);

        Assert.Equal([CilOperation.Nop, CilOperation.Return], result.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal([CilOperation.LoadNull, CilOperation.Return], body.Instructions.Select(static instruction => instruction.Operation));
    }

    // What a dropped construction leaves is looked at again, until none is dropped.
    [Fact]
    public void ThePassesRunAgainAfterEachDroppedConstruction()
    {
        CilMethodBody[] dropped = [Body(I(CilOperation.Pop), I(CilOperation.Return)), Body(I(CilOperation.Return))];
        _constructions.Answers.AddRange(dropped);

        Assert.Same(dropped[1], Eliminator(true).Rewrite(Body(I(CilOperation.LoadNull), I(CilOperation.Return))));
        Assert.Equal((3, 3, 3, 3), (_stores.Calls, _pushes.Calls, _constructions.Calls, _entries.Calls));
    }

    private UnusedAllocationEliminator Eliminator(bool enabled) => new(_stores, _pushes, _constructions, _entries, enabled);

    private sealed class Constructions : IMethodRewriteRule
    {
        public List<CilMethodBody> Answers { get; } = [];

        public int Calls { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body) => Calls++ < Answers.Count ? Answers[Calls - 1] : body;
    }

    private sealed class Stores : IUnreadStoreRewriter
    {
        public List<bool> Answers { get; } = [];

        public int Calls { get; private set; }

        public bool Rewrite(CilInstruction[] instructions) => Calls++ < Answers.Count && Answers[Calls - 1];
    }

    private sealed class Pushes : IUnusedPushRewriter
    {
        public List<bool> Answers { get; } = [];

        public Action<CilInstruction[]>? Rewrite { get; set; }

        public int Calls { get; private set; }

        public IReadOnlySet<int>? AskedEntries { get; private set; }

        bool IUnusedPushRewriter.Rewrite(CilInstruction[] instructions, IReadOnlySet<int> entries)
        {
            AskedEntries = entries;
            var changed = Calls++ < Answers.Count && Answers[Calls - 1];
            if (changed)
            {
                Rewrite?.Invoke(instructions);
            }
            return changed;
        }
    }

    private sealed class Entries : INonFallthroughEntryFinder
    {
        public IReadOnlySet<int> Offsets { get; } = new HashSet<int>();

        public int Calls { get; private set; }

        public IReadOnlySet<int> Find(CilMethodBody body)
        {
            Calls++;
            return Offsets;
        }
    }
}
