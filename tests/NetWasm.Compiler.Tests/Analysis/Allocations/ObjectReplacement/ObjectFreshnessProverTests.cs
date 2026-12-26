// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;
using Repository = NetWasm.Compiler.Tests.Analysis.Constants.NonNullTestSupport.Repository;

// The prover with its own steps, over whole bodies.
public sealed class ObjectFreshnessProverTests
{
    // Finds the stacks as the compiler does, which code nothing reaches has none of.
    private static readonly ObjectReplacementMethodReader Reader = new(
        new ControlFlowGraphBuilderFactory().Create(),
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Repository(), new Repository(), new Repository()),
        new HandlerInstructionFinder());

    private static ObjectFreshnessProver Prover() => ObjectFreshnessProverFactory.Create();

    // Every newobj is an allocation, and every load of locals 0 and 1 a use.
    private static bool Proves(CilBuilder code, params CilExceptionRegion[] regions) => Proves(Prover(), Facts(Body(code, regions)));

    private static bool Proves(IObjectFreshnessProver prover, ObjectReplacementMethod method)
    {
        var body = method.Body;
        var at = Enumerable.Range(0, body.Instructions.Length).ToArray();
        return prover.Proves(
            method,
            [.. at.Where(index => body.Instructions[index].Operation == CilOperation.NewObject)
                .Select(index => Allocation(index, ((CilOperand.Index)body.Instructions[index + 1].Operand).Value))],
            new HashSet<int> { 0, 1 },
            [.. at.Where(index => body.Instructions[index].Operation == CilOperation.LoadLocal)
                .Select(static index => new ObjectUse(index, index + 1, ObjectUseKind.Drop, null))]);
    }

    private static CilBuilder Drop(CilBuilder code, int local) => code.Load(local).Op(CilOperation.Pop);

    [Fact]
    public void ALoadOfTheNewestObjectIsFresh()
    {
        Assert.True(Proves(Drop(Drop(new CilBuilder().New(0), 0).New(1), 1).Return()));
        Assert.True(Proves(Drop(new CilBuilder().New(0).Copy(0, 1), 1).Return()));
        Assert.False(Proves(Drop(new CilBuilder().New(0).New(1), 0).Return()));
        // Not yet allocated: null.
        Assert.False(Proves(Drop(new CilBuilder(), 0).Return()));
    }

    [Fact]
    public void PathsThatDisagreeLeaveALocalStale()
    {
        CilBuilder Diamond(int other) => Drop(new CilBuilder().New(0).Op(CilOperation.LoadInt32, 1)
            .Branch(CilOperation.BranchIfTrue, "join").New(other).Label("join"), 0).Return();

        // One path holds the first allocation's object, the other the second's.
        Assert.False(Proves(Diamond(0)));
        Assert.False(Proves(Diamond(1)));
    }

    // The state the loop's end brings back is what makes its start stale, a walk later.
    [Fact]
    public void ALoopsLaterRoundsAreFollowed()
    {
        CilBuilder Loop(Func<CilBuilder, CilBuilder> round) => round(new CilBuilder().New(0).Label("loop"))
            .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "loop").Return();

        Assert.True(Proves(Loop(static code => Drop(code, 0))));
        Assert.True(Proves(Loop(static code => Drop(code.New(1), 1))));
        Assert.False(Proves(Loop(static code => Drop(code, 0).New(1))));
    }

    // try { new 1; } catch { use 0; }: the handler may start after the newer object is made.
    [Fact]
    public void AHandlerSeesEveryPointOfItsRegion()
    {
        CilBuilder Code(Func<CilBuilder, CilBuilder> guarded) => Drop(guarded(new CilBuilder().New(0)).Branch(CilOperation.Leave, "end")
            .Op(CilOperation.Pop), 0).Branch(CilOperation.Leave, "end").Label("end").Return();

        Assert.False(Proves(Code(static code => code.New(1)), new CilExceptionRegion(CilExceptionRegionKind.Catch, 2, 3, 5, 4, PairKey, null)));
        Assert.True(Proves(Code(static code => code.Op(CilOperation.Nop)), new CilExceptionRegion(CilExceptionRegionKind.Catch, 2, 2, 4, 4, PairKey, null)));
    }

    // A block nothing reaches loads nothing.
    [Fact]
    public void AnUnreachedBlockIsNotRead() =>
        Assert.True(Proves(Drop(new CilBuilder().Branch(CilOperation.Branch, "end"), 0).Label("end").Return()));

    // The same answers as walking the whole method until nothing changes, over bodies of random stores, loads and branches,
    // half of them with protected regions, one in another in half of those. Both answers must come up often, or the bodies tell nothing.
    [Fact]
    public void RandomBodiesAnswerAsAWholeWalkDoes()
    {
        var random = new Random(20261226);
        var proven = 0;
        for (var body = 0; body < 6000; body++)
        {
            var code = RandomBody(random);
            var method = Reader.Read(code, new NonFallthroughEntryFinder().Find(code));
            var expected = Proves(new WholeWalk(), method);
            Assert.True(expected == Proves(Prover(), method), $"body {body}: {expected}\n{Text(code)}");
            if (expected) proven++;
        }

        Assert.InRange(proven, 1000, 5000);
    }

    private static string Text(CilMethodBody body) =>
        string.Join("\n", body.Instructions.Select(static instruction => $"{instruction.Offset} {instruction.Operation} {instruction.Operand}"));

    // Pieces, half of the time after an object both locals hold, that run on into the next or branch to any other. Some are
    // protected by a handler or a filter and its handler, which each load a local, and some of those by an outer region
    // around the inner one and its handler. Control runs into a protected piece at its region's first and leaves a region by
    // leave alone.
    private static CilMethodBody RandomBody(Random random)
    {
        var code = new CilBuilder();
        var pieces = random.Next(2, 9);
        var regions = RandomRegions(random, pieces);
        var written = new List<CilExceptionRegion>();
        var starts = new List<int>();
        var length = 0;
        for (var piece = 0; piece < pieces; piece++)
        {
            starts.Add(length);
            code.Label("p" + piece).Op(CilOperation.Nop);
            length++;
            if (piece == 0 && random.Next(2) == 0)
            {
                code.New(0).Copy(0, 1);
                length += 4;
            }

            for (var step = random.Next(0, 4); step > 0; step--)
            {
                var local = random.Next(2);
                _ = random.Next(5) switch
                {
                    0 or 1 => code.New(local),
                    2 => code.Copy(local, 1 - local),
                    _ => Drop(code, local),
                };
                length += 2;
            }

            // The outer region is the last, so a target it moves is looked at by no other.
            var target = regions.Aggregate(random.Next(pieces + 1),
                (chosen, region) => !region.Holds(piece) && region.Holds(chosen) ? region.End : chosen);
            var leaves = regions.Any(region => region.Holds(piece) && !region.Holds(target));
            if (random.Next(3) == 0 && !leaves)
            {
                code.Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "p" + target);
                length += 2;
            }
            else if (random.Next(5) == 0)
            {
                code.Branch(leaves ? CilOperation.Leave : CilOperation.Branch, "p" + target);
                length++;
            }

            foreach (var region in regions.Where(region => region.End == piece + 1))
            {
                code.Branch(CilOperation.Leave, "p" + Outside(random, region));
                length++;
                var (start, tried) = (starts[region.First], length - starts[region.First]);
                int? filter = random.Next(2) == 0 ? length : null;
                if (filter is not null)
                {
                    Drop(code.Op(CilOperation.Pop), random.Next(2)).Op(CilOperation.LoadInt32, 1).Op(CilOperation.EndFilter);
                    length += 5;
                }

                Drop(code.Op(CilOperation.Pop), random.Next(2)).Branch(CilOperation.Leave, "p" + Outside(random, region));
                written.Add(new(filter is null ? CilExceptionRegionKind.Catch : CilExceptionRegionKind.Filter, start, tried, length, 4,
                    filter is null ? PairKey : null, filter));
                length += 4;
            }
        }

        code.Label("p" + pieces).Return();
        return Body(code, [.. written]);
    }

    // The pieces a region protects.
    private sealed record Pieces(int First, int End)
    {
        public bool Holds(int piece) => piece >= First && piece < End;
    }

    // None, one, or one and another around it.
    private static ImmutableArray<Pieces> RandomRegions(Random random, int pieces)
    {
        if (random.Next(2) != 0) return [];
        var first = random.Next(pieces);
        var inner = new Pieces(first, random.Next(first + 1, pieces + 1));
        return random.Next(2) == 0
            ? [inner]
            : [inner, new(random.Next(inner.First + 1), random.Next(inner.End, pieces + 1))];
    }

    // Where control goes from a region or its handler: on, or back to a piece before it.
    private static int Outside(Random random, Pieces region) =>
        random.Next(3) == 0 && region.First > 0 ? random.Next(region.First) : region.End;

    // What each local holds where each block starts, lowered until nothing changes: an allocation's newest object, by
    // number, or -1 for none, an older one or one that depends on the way there.
    private sealed class WholeWalk : IObjectFreshnessProver
    {
        public bool Proves(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations, IReadOnlySet<int> locals,
            ImmutableArray<ObjectUse> uses)
        {
            var states = new Dictionary<int, int[]> { [0] = [-1, -1] };
            while (true)
            {
                var (changed, stale) = (false, false);
                foreach (var block in method.Graph.Blocks.Where(block => states.ContainsKey(block.Index)))
                {
                    var state = states[block.Index].ToArray();
                    foreach (var instruction in block.Instructions)
                    {
                        var index = method.Indices[instruction.Offset];
                        foreach (var region in method.Body.ExceptionRegions.Where(region => index >= region.TryOffset && index < region.TryOffset + region.TryLength))
                        {
                            changed |= Lower(states, method.Blocks[region.HandlerOffset], state);
                            if (region.FilterOffset is { } filter) changed |= Lower(states, method.Blocks[filter], state);
                        }

                        if (instruction.Operation == CilOperation.LoadLocal && uses.Any(use => use.Load == index)) stale |= state[LocalOf(index)] < 0;
                        if (instruction.Operation != CilOperation.StoreLocal) continue;
                        var made = allocations.FirstOrDefault(allocation => allocation.Index + 1 == index);
                        if (made is null)
                        {
                            state[LocalOf(index)] = state[LocalOf(index - 1)];
                            continue;
                        }

                        Array.Fill(state, -1);
                        state[made.Local] = allocations.IndexOf(made);
                    }

                    foreach (var successor in method.Graph.Successors[block.Index]) changed |= Lower(states, successor, state);
                }

                if (!changed) return !stale;
            }

            int LocalOf(int index) => ((CilOperand.Index)method.Body.Instructions[index].Operand).Value;
        }

        private static bool Lower(Dictionary<int, int[]> states, int block, int[] state)
        {
            if (states.TryAdd(block, [.. state])) return true;
            var kept = states[block];
            var changed = false;
            for (var local = 0; local < kept.Length; local++)
            {
                if (kept[local] == state[local] || kept[local] < 0) continue;
                (kept[local], changed) = (-1, true);
            }

            return changed;
        }
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => Prover().Proves(null!, [], new HashSet<int>(), []));
        Assert.Throws<ArgumentNullException>(() => Prover().Proves(Facts(Body(new CilBuilder().Return())), [], null!, []));
    }
}
