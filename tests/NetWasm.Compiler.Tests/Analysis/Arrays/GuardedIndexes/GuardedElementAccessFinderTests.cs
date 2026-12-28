// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.GuardedIndexes;

// The accesses of an unrolled loop, found from its instructions, and what each condition they rest on is there for: with it
// changed, the access keeps its check.
public sealed class GuardedElementAccessFinderTests
{
    private static string Find(string text, params (string, string, string, string)[] regions)
    {
        var code = new GuardedIndexFixture(text, regions);
        return string.Join(" ", GuardedElementAccessFinderFactory.Create(new NoCalls(), GuardedIndexFixture.Dominance()).Find(code.Flow, new HashSet<int>())
            .Select(access => $"{code.Name(access.Offset)}+{access.ElementOffset}"));
    }

    private static string With(string old, string changed)
    {
        Assert.Contains(old, GuardedIndexFixture.Unrolled.ReplaceLineEndings("\n"));
        return GuardedIndexFixture.Unrolled.ReplaceLineEndings("\n").Replace(old, changed);
    }

    [Fact]
    public void AGroupAndTheLoopThatRunsTheRestNeedNoChecks() => Assert.Equal("first+0 last+3 single+0", Find(GuardedIndexFixture.Unrolled));

    // The last element of a group needs the guard to stop short by at least its distance; a guard that stops shorter than the
    // step, or by an amount that may be below zero, lets the counter wrap, which leaves nothing proven.
    [Theory]
    [InlineData("ldc 3\nsub", "ldc 2\nsub", "")]
    [InlineData("ldc 3\nsub", "ldc 4\nsub", "first+0 last+3 single+0")]
    [InlineData("ldc 3\nsub", "ldc -3\nsub", "")]
    [InlineData("ldc 3\nsub", "ldarg 1\nsub", "")]
    [InlineData("ldc 3\nadd\nlast", "ldc 4\nadd\nlast", "first+0 single+0")]
    // An index below the counter could be below zero.
    [InlineData("ldc 3\nadd\nlast", "ldc -1\nadd\nlast", "first+0 single+0")]
    // The counter and constants on the way sum to its distance.
    [InlineData("ldc 3\nadd\nlast", "ldc -1\nadd\nldc 4\nadd\nlast", "first+0 last+3 single+0")]
    [InlineData("ldc 3\nadd\nlast", "ldarg 1\nadd\nlast", "first+0 single+0")]
    public void TheDistanceStaysWithinTheGuards(string old, string changed, string proven) => Assert.Equal(proven, Find(With(old, changed)));

    // A counter that may start below zero, or wrap, proves nothing: a step of the group at most its size keeps it within int.
    [Theory]
    [InlineData("ldc 0\nstloc i", "ldc -1\nstloc i", "")]
    [InlineData("ldc 0\nstloc i", "ldarg 1\nstloc i", "")]
    [InlineData("ldc 0\nstloc i", "ldc 7\nstloc i", "first+0 last+3 single+0")]
    [InlineData("ldc 4\nadd\nstloc i", "ldc 5\nadd\nstloc i", "")]
    [InlineData("ldc 4\nadd\nstloc i", "ldc -4\nadd\nstloc i", "")]
    [InlineData("ldloc i\nldc 4\nadd\nstloc i", "ldarg 1\nstloc i", "")]
    public void TheCounterStaysAtOrAboveZero(string old, string changed, string proven) => Assert.Equal(proven, Find(With(old, changed)));

    // The counter stored between the guard and an access, or between its load and the access, is another value.
    [Theory]
    [InlineData("enter:", "enter:\nldloc i\nldc 1\nadd\nstloc i", "")]
    [InlineData("first: ldelem", "ldc 9\nstloc i\nfirst: ldelem", "single+0")]
    // What the first access read before the store still counts.
    [InlineData("first: ldelem\npop", "first: ldelem\npop\nldc 9\nstloc i", "first+0 single+0")]
    public void AStoreToTheCounterEndsItsBound(string old, string changed, string proven) => Assert.Equal(proven, Find(With(old, changed)));

    // Another array, or the same local holding another one, has another length.
    [Theory]
    [InlineData("enter:", "enter:\nldloc b\nstloc a", "single+0")]
    [InlineData("next:", "next:\nldloc b\nstloc a", "single+0")]
    [InlineData("ldloc a\nldloc i\nfirst", "ldloc b\nldloc i\nfirst", "last+3 single+0")]
    [InlineData("first: ldelem\npop", "first: ldelem\npop\nldloc b\nstloc a", "single+0")]
    [InlineData("stloc len\n", "stloc len\nldloc b\nstloc a\n", "single+0")]
    [InlineData("ldlen\nconv\nstloc len", "ldloc b\nstloc a\nldlen\nconv\nstloc len", "single+0")]
    [InlineData("pop\nnext:", "pop\nldloca a\npop\nnext:", "")]
    public void AStoreToTheArrayEndsItsBound(string old, string changed, string proven) => Assert.Equal(proven, Find(With(old, changed)));

    // The length local holds the array's length only where nothing else stored it and its address is not taken.
    [Theory]
    [InlineData("next:", "next:\nldc 9\nstloc len", "single+0")]
    [InlineData("ldlen\nconv\nstloc len", "ldlen\npop\nldc 9\nstloc len", "single+0")]
    [InlineData("ldloc a\nldlen\nconv\nstloc len", "ldc 9\nstloc len", "single+0")]
    // A length that may be below zero lets the guard's subtraction wrap, and the counter with it.
    [InlineData("next:", "next:\nldarg 1\nstloc len", "")]
    [InlineData("ldloc a\nldlen\nconv\nstloc len", "ldarg 1\nbrtrue group\nldloc a\nldlen\nconv\nstloc len", "")]
    [InlineData("next:", "next:\nldloca len\npop", "")]
    public void AnotherLengthBoundsNothing(string old, string changed, string proven) => Assert.Equal(proven, Find(With(old, changed)));

    // An index of 0 to 7 whichever way the accesses are reached, so only the guard decides whether they are proven.
    private const string Straight =
        "ldarg 0\nstloc a\nldarg 1\nldc 7\nand\nstloc i\nbefore: nop\nldloc i\nldloc a\nldlen\nconv\nldc 3\nsub\nbge end\n" +
        "enter: ldloc a\nldloc i\nfirst: ldelem\npop\nldloc a\nldloc i\nldc 3\nadd\nlast: ldelem\npop\nafter: nop\nend: ret";

    [Theory]
    [InlineData("before: nop", "before: nop", "first+0 last+3")]
    // Around the guard: by a branch, by a switch's tests, and back from its other side.
    [InlineData("before: nop", "ldarg 1\nbrtrue enter\nbefore: nop", "")]
    [InlineData("before: nop", "ldarg 1\nldc 0\nble enter\nldarg 1\nldc 1\nble end\nbefore: nop", "")]
    [InlineData("end: ret", "end: ldarg 1\nbrtrue enter\nret", "")]
    // Back from its own side the bound still holds, until the index is another one.
    [InlineData("after: nop", "after: ldarg 1\nbrtrue enter", "first+0 last+3")]
    [InlineData("after: nop", "after: ldc 7\nstloc i\nldarg 1\nbrtrue enter", "")]
    // The other side of the guard.
    [InlineData("bge end", "blt end", "")]
    [InlineData("bge end", "bltun end", "")]
    public void EveryWayToAnAccessPassesTheGuardOnItsSide(string old, string changed, string proven) =>
        Assert.Equal(proven, Find(Straight.Replace(old, changed)));

    // An unsigned test keeps an index of any value from going below zero too.
    private const string Tested =
        "ldarg 0\nstloc a\nldarg 1\nstloc i\nldarg 0\nstloc b\nldloc i\nldloc a\nldlen\nconv\nbgeun end\n" +
        "enter: ldloc a\nldloc i\nread: ldelem\npop\nend: ret";

    [Theory]
    [InlineData("bgeun end", "bgeun end", "read+0")]
    [InlineData("ldloc i\nldloc a\nldlen\nconv\nbgeun end", "ldloc a\nldlen\nconv\nldloc i\nbleun end", "read+0")]
    [InlineData("bgeun end", "bltun enter\nbr end", "read+0")]
    [InlineData("ldloc i\nldloc a\nldlen\nconv\nbgeun end", "ldloc a\nldlen\nconv\nldloc i\nbgtun enter\nbr end", "read+0")]
    [InlineData("ldlen\nconv\nbgeun", "ldlen\nbgeun", "read+0")]
    // The other side, and a test the length itself passes.
    [InlineData("bgeun end", "bltun end", "")]
    [InlineData("bgeun end", "bgtun end", "")]
    [InlineData("bgeun end", "bleun enter\nbr end", "")]
    // Another index or array by the time of the access, or from the start.
    [InlineData("enter:", "enter: ldc 9\nstloc i\n", "")]
    [InlineData("enter:", "enter: ldloc b\nstloc a\n", "")]
    [InlineData("enter: ldloc a", "enter: ldloc b", "")]
    [InlineData("ldloc i\nread", "ldloc len\nread", "")]
    [InlineData("ldloc i\nread", "ldloc i\nldc 1\nadd\nread", "")]
    [InlineData("ldloc i\nldloc a\nldlen\nconv\nbgeun", "ldloc i\nldc 1\nadd\nldloc a\nldlen\nconv\nbgeun", "")]
    [InlineData("ldlen\nconv\nbgeun end", "ldlen\nconv\nldc 9\nstloc i\nbgeun end", "")]
    [InlineData("ldlen\nconv\nbgeun end", "ldlen\nconv\nldloc b\nstloc a\nbgeun end", "")]
    // A way around the test, and slots whose addresses the method takes.
    [InlineData("ldarg 0\nstloc b\n", "ldarg 0\nstloc b\nldarg 1\nbrtrue enter\n", "")]
    [InlineData("end: ret", "end: ldloca i\npop\nret", "")]
    [InlineData("end: ret", "end: ldloca a\npop\nret", "")]
    // Compared as wider values.
    [InlineData("ldloc i\nldloc a\nldlen\nconv\nbgeun", "ldloc i\nconv8\nldloc a\nldlen\nconv8\nbgeun", "")]
    public void AnUnsignedTestIsAGuardOfTheSameKind(string old, string changed, string proven)
    {
        Assert.Contains(old, Tested);
        Assert.Equal(proven, Find(Tested.Replace(old, changed)));
    }

    // A back edge or a switch, lowered to its tests, into the group, and an access on the guard's other side.
    [Theory]
    [InlineData("br group", "br enter", "single+0")]
    [InlineData("stloc len\n", "stloc len\nldarg 1\nldc 0\nble enter\nldarg 1\nldc 1\nble end\n", "")]
    [InlineData("end:\nret", "end:\nldloc a\nldloc i\nother: ldelem\npop\nret", "first+0 last+3 single+0")]
    public void EveryWayToAnAccessPassesItsGuard(string old, string changed, string proven) => Assert.Equal(proven, Find(With(old, changed)));

    // A finally runs whichever way its protected block ends.
    [Fact]
    public void AHandlerIsNotReachedThroughAGuard() => Assert.Equal("", Find(
        "start: ldarg 1\nldarg 0\nldlen\nconv\nbge off\nleave out\noff: leave out\nhandler: ldarg 0\nldarg 1\nwrong: ldelem\npop\nendfinally\nout: ret",
        ("start", "handler", "handler", "out")));

    // The index as another width holds it, or converted after its sum may have wrapped, is another value; so is another local,
    // and a counter whose address the method takes.
    [Theory]
    [InlineData("ldloc i\nfirst", "ldloc i\nconv8\nconv\nfirst", "last+3 single+0")]
    [InlineData("ldloc i\nfirst", "ldloc i\nconvi\nfirst", "last+3 single+0")]
    [InlineData("add\nlast", "add\nconvi\nlast", "first+0 single+0")]
    [InlineData("next:", "next:\nldloca i\npop", "")]
    [InlineData("ldloc i\nfirst", "ldloc len\nfirst", "last+3 single+0")]
    public void OnlyTheCounterItselfIsBounded(string old, string changed, string proven) => Assert.Equal(proven, Find(With(old, changed)));

    // Every kind of access, a store's value above its index.
    [Fact]
    public void AStoreAndAnAddressAreAccessesToo() => Assert.Equal("first+0 last+3 single+0", Find(With("first: ldelem\n", "first: ldelema\n")
        .Replace("last: ldelem\npop", "ldc 1\nlast: stelem")));

    // The bound's direct form holds in a protected region too; a length local is not followed there.
    [Fact]
    public void AMethodWithAHandlerKeepsOnlyTheBoundsOnTheArraysOwnLength() => Assert.Equal("single+0", Find(
        With("ret", "leave out\ncatching:\nendfinally\nout: ret"), ("group", "catching", "catching", "out")));

    [Fact]
    public void AMethodWithoutElementAccessesIsNotRead()
    {
        var unused = new Unused();
        Assert.Empty(new GuardedElementAccessFinder(unused, new SlotElementAccessReader(new HeldSlotResolver()), unused).Find(new GuardedIndexFixture("ret").Flow, new HashSet<int>()));
    }

    // What another rule proved needs no second proof, and where that is every access, no analysis.
    [Fact]
    public void AProvenAccessIsNotAskedAboutAgain()
    {
        var code = new GuardedIndexFixture(GuardedIndexFixture.Unrolled);
        var finder = GuardedElementAccessFinderFactory.Create(new NoCalls(), GuardedIndexFixture.Dominance());
        Assert.Equal([code["last"]], finder.Find(code.Flow, new HashSet<int> { code["first"], code["single"] }).Select(static access => access.Offset));
        var unused = new Unused();
        Assert.Empty(new GuardedElementAccessFinder(unused, new SlotElementAccessReader(new HeldSlotResolver()), unused)
            .Find(code.Flow, new HashSet<int> { code["first"], code["last"], code["single"] }));
    }

    // An index that is no counter plus a constant leaves nothing to ask the bounds.
    [Fact]
    public void AnAccessAtNoSlotAsksForNoBounds() => Assert.Empty(new GuardedElementAccessFinder(GuardedIndexFixture.Slots(), new SlotElementAccessReader(new HeldSlotResolver()), new Unused())
        .Find(new GuardedIndexFixture("ldarg 0\nldc 2\nldelem\npop\nldarg 0\nldarg 1\nldarg 1\nmul\nldelem\npop\nret").Flow, new HashSet<int>()));

    [Fact]
    public void NeedsItsCollaborators()
    {
        var unused = new Unused();
        var reader = new SlotElementAccessReader(new HeldSlotResolver());
        Assert.Throws<ArgumentNullException>(() => new GuardedElementAccessFinder(null!, reader, unused));
        Assert.Throws<ArgumentNullException>(() => new GuardedElementAccessFinder(unused, null!, unused));
        Assert.Throws<ArgumentNullException>(() => new GuardedElementAccessFinder(unused, reader, null!));
        Assert.Throws<ArgumentNullException>(() => new SlotElementAccessReader(null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, 0));
        Assert.Throws<ArgumentNullException>(() => new GuardedElementAccessFinder(unused, new SlotElementAccessReader(new HeldSlotResolver()), unused).Find(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => new GuardedElementAccessFinder(unused, reader, unused).Find(new GuardedIndexFixture("ret").Flow, null!));
        Assert.Throws<ArgumentNullException>(() => GuardedElementAccessFinderFactory.Create(null!, GuardedIndexFixture.Dominance()));
        Assert.Throws<ArgumentNullException>(() => GuardedElementAccessFinderFactory.Create(new NoCalls(), null!));
    }

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }

    private sealed class Unused : IHeldSlotsReader, IArrayIndexBoundsAnalysis
    {
        public HeldSlots Read(ValidatedControlFlowGraph controlFlow) => throw new InvalidOperationException();

        public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> BoundsAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets) =>
            throw new InvalidOperationException();
    }
}
