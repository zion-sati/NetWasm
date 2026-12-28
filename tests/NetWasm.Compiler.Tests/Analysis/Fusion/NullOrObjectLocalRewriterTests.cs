// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static ShownBodies;

// Local 0 is given a new object, and local 1 holds null or that object.
public sealed class NullOrObjectLocalRewriterTests
{
    private static readonly NonFallthroughEntryFinder Entries = new();
    private static readonly LocalUseReader Uses = new();
    private static readonly Constructions New = new();
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ControlFlowDominanceAnalyzer Dominance = new(new DominatorTreeBuilder());
    private static readonly StoreReachDecider Reach = new();
    private static readonly ReachingStores Reaching = new(StoredSlots.LocalsAndTheirStart);
    private static readonly NullOrObjectLocalReader Reader = new(Entries, Uses, New);
    private static readonly NullOrObjectLocalFinder Finder = new(Reader, Graphs, Dominance, Reach, Reaching, new MadeWhileHeldDecider());

    private static CilMethodBody Rewrite(CilMethodBody body) => new NullOrObjectLocalRewriter(Finder, new Calls()).Rewrite(body);

    private static CilBuilder Clear(CilBuilder code, int local = 1) => code.Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, local);

    private static CilBuilder Unless(CilBuilder code, string label) => code.Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, label);

    // held = null; if (...) held = made; if (held != null) use(held);
    [Fact]
    public void AHeldObjectIsAFlagAndItsOwnLocal()
    {
        var body = Rewrite(Body(Unless(Clear(new CilBuilder().New(0)), "test").Copy(0, 1).Label("test").Load(1)
            .Branch(CilOperation.BranchIfFalse, "end").Load(1).Op(CilOperation.Pop).Label("end").Return()));

        Assert.Equal("NewObject StoreLocal:0 LoadInt32 StoreLocal:3 LoadInt32 BranchIfTrue->8 LoadInt32 StoreLocal:3 " +
            "LoadLocal:3 BranchIfFalse->12 LoadLocal:0 Pop Return", Show(body));
        Assert.Equal([0, 1, 1], body.Instructions.Where(static instruction => instruction.Operation == CilOperation.LoadInt32)
            .Select(static instruction => ((CilOperand.ConstantI4)instruction.Operand).Value));
        Assert.Equal(CliValueKind.I4, body.Locals[3]);
        Assert.Equal(Int32, body.LocalSignatureTypes[3]);
    }

    // As a foreach's finally disposes the enumerator, if there is one yet.
    [Fact]
    public void AFinallyThatTestsTheObjectReadsTheFlag()
    {
        var code = Clear(new CilBuilder().New(0)).Label("try").Copy(0, 1).Load(1).Op(CilOperation.Pop).Branch(CilOperation.Leave, "end")
            .Label("finally").Load(1).Branch(CilOperation.BranchIfTrue, "close").Branch(CilOperation.Branch, "closed")
            .Label("close").Load(1).Op(CilOperation.Pop).Label("closed").Op(CilOperation.EndFinally).Label("end").Return();
        var body = Rewrite(Body(code, new CilExceptionRegion(CilExceptionRegionKind.Finally, 4, 5, 9, 6, null, null)));

        Assert.Equal("NewObject StoreLocal:0 LoadInt32 StoreLocal:3 LoadInt32 StoreLocal:3 LoadLocal:0 Pop Leave->15 " +
            "LoadLocal:3 BranchIfTrue->12 Branch->14 LoadLocal:0 Pop EndFinally Return", Show(body));
    }

    // held = null; try { made = new(); held = made; } finally { if (held != null) use(held); }: an exception may enter the finally
    // before the object is made, and held says so. again: whether it all runs again, and what clears held first.
    [Theory]
    [InlineData("once", true)]
    [InlineData("again from the clear", true)]
    [InlineData("again while held", false)]
    [InlineData("with no clear ahead", false)]
    public void AFinallyThatMayRunBeforeTheObjectIsMadeReadsTheFlag(string again, bool rewritten)
    {
        // 0 clear, 2 nop, 3 new, 5 copy, 7 leave, 8 test, 10 br, 11 use, 13 endfinally, 14 end.
        var start = again == "with no clear ahead" ? new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop) : Clear(new CilBuilder().Label("clear"));
        var code = start.Label("try").Op(CilOperation.Nop).New(0).Copy(0, 1).Branch(CilOperation.Leave, "end")
            .Load(1).Branch(CilOperation.BranchIfTrue, "close").Branch(CilOperation.Branch, "closed").Label("close").Load(1).Op(CilOperation.Pop)
            .Label("closed").Op(CilOperation.EndFinally).Label("end");
        code = again switch
        {
            "again from the clear" => Unless(code, "clear"),
            "again while held" => Unless(code, "try"),
            _ => Clear(code),
        };
        var body = Body(code.Return(), new CilExceptionRegion(CilExceptionRegionKind.Finally, 3, 5, 8, 6, null, null));

        var result = Rewrite(body);

        if (rewritten)
        {
            Assert.StartsWith("LoadInt32 StoreLocal:3 Nop NewObject StoreLocal:0 LoadInt32 StoreLocal:3 Leave->14 LoadLocal:3 BranchIfTrue->11 " +
                "Branch->13 LoadLocal:0 Pop EndFinally", Show(result), StringComparison.Ordinal);
        }
        else
        {
            Assert.Same(body, result);
        }
    }

    // while (...) { made = new(); held = null; held = made; use(held); }: held still has the one before when the next is made, but
    // no load comes ahead of the next store.
    [Fact]
    public void AnObjectStoredAgainBeforeEachUseIsAFlag()
    {
        var body = Body(Unless(Clear(new CilBuilder().Label("again").New(0)).Copy(0, 1).Load(1).Op(CilOperation.Pop), "again").Return());

        Assert.StartsWith("NewObject StoreLocal:0 LoadInt32 StoreLocal:3 LoadInt32 StoreLocal:3 LoadLocal:0 Pop", Show(Rewrite(body)), StringComparison.Ordinal);
    }

    // held = made; try { other = new(); } catch when (Stores(ref held) && false) { } catch { use(held); }: the second clause finds what
    // the first one's filter stored.
    [Theory]
    [InlineData("nothing", true)]
    [InlineData("null", false)]
    [InlineData("the object", false)]
    public void ALocalAFilterStoresStays(string stored, bool rewritten)
    {
        // 0 clear, 2 new, 4 copy, 6 new, 8 leave, 9 pop, 10 store, 12 load, 13 endfilter, 14 pop, 15 leave, 16 pop, 17 use, 19 leave, 20 end.
        var code = Clear(new CilBuilder()).New(0).Copy(0, 1).New(2).Branch(CilOperation.Leave, "end").Op(CilOperation.Pop);
        code = stored switch
        {
            "null" => Clear(code),
            "the object" => code.Copy(0, 1),
            _ => code.Op(CilOperation.Nop).Op(CilOperation.Nop),
        };
        var body = Body(code.Op(CilOperation.LoadInt32, 0).Op(CilOperation.EndFilter).Op(CilOperation.Pop).Branch(CilOperation.Leave, "end")
                .Op(CilOperation.Pop).Load(1).Op(CilOperation.Pop).Branch(CilOperation.Leave, "end").Label("end").Return(),
            new CilExceptionRegion(CilExceptionRegionKind.Filter, 6, 3, 14, 2, null, 9),
            new CilExceptionRegion(CilExceptionRegionKind.Catch, 6, 3, 16, 4, PairKey, null));

        Assert.Equal(rewritten, !ReferenceEquals(body, Rewrite(body)));
    }

    // The object's own local can't say in a handler that it holds one, so the calls on the object are made direct here.
    [Fact]
    public void ACallOnTheObjectIsDirect()
    {
        var called = Method(2, "Dispose", isStatic: false, Other);
        var body = Rewrite(Body(Clear(new CilBuilder().New(0)).Copy(0, 1).Load(1).Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(called)).Return()));

        Assert.Equal("NewObject StoreLocal:0 LoadInt32 StoreLocal:3 LoadInt32 StoreLocal:3 LoadLocal:0 Call Return", Show(body));
        Assert.Equal(new CilOperand.MethodInstance(Calls.Target), body.Instructions[7].Operand);
    }

    [Fact]
    public void EachSuchLocalHasAFlagOfItsOwn()
    {
        var body = Rewrite(Body(Clear(Clear(new CilBuilder().New(0)), 2).Copy(0, 1).Copy(0, 2).Load(1).Op(CilOperation.Pop).Load(2).Op(CilOperation.Pop).Return()));

        Assert.EndsWith("LoadInt32 StoreLocal:3 LoadInt32 StoreLocal:4 LoadLocal:0 Pop LoadLocal:0 Pop Return", Show(body), StringComparison.Ordinal);
        Assert.Equal(5, body.Locals.Length);
        Assert.Equal(5, body.LocalSignatureTypes.Length);
    }

    public static TheoryData<string> Kept() =>
    [
        "never null", "always null", "of two objects", "an argument", "a joined value", "address taken", "not a new object", "of a local stored twice",
        "used unless it is found", "used with no test", "cleared after the test", "used past the test's join", "used right after a test of nothing", "tested elsewhere", "made after it is held",
        "held since the time before", "held before it is made", "held at its start", "in code nothing reaches",
    ];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherLocalStays(string why)
    {
        var made = new CilBuilder().New(0);
        CilBuilder Maybe() => Unless(Clear(new CilBuilder().New(0)), "test").Copy(0, 1).Label("test");
        var body = Body((why switch
        {
            "never null" => made.Copy(0, 1).Load(1).Op(CilOperation.Pop),
            "always null" => Clear(made).Load(1).Op(CilOperation.Pop),
            "of two objects" => Clear(made.New(2)).Copy(0, 1).Copy(2, 1).Load(1).Op(CilOperation.Pop),
            "an argument" => Clear(made).Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 1).Load(1).Op(CilOperation.Pop),
            "a joined value" => Unless(Clear(made).Load(0), "store").Op(CilOperation.Pop).Op(CilOperation.LoadNull).Load(0).Op(CilOperation.Pop)
                .Label("store").Local(CilOperation.StoreLocal, 1).Load(1).Op(CilOperation.Pop),
            "address taken" => Clear(made).Copy(0, 1).Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop).Load(1).Op(CilOperation.Pop),
            "not a new object" => Clear(new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 0)).Copy(0, 1).Load(1).Op(CilOperation.Pop),
            "of a local stored twice" => Clear(made.New(0)).Copy(0, 1).Load(1).Op(CilOperation.Pop),
            "used unless it is found" => Maybe().Load(1).Branch(CilOperation.BranchIfTrue, "end").Load(1).Op(CilOperation.Pop).Label("end"),
            "used with no test" => Maybe().Load(1).Op(CilOperation.Pop),
            "cleared after the test" => Clear(Maybe().Load(1).Branch(CilOperation.BranchIfFalse, "end")).Load(1).Op(CilOperation.Pop).Label("end"),
            "used past the test's join" => Maybe().Load(1).Branch(CilOperation.BranchIfFalse, "end").Op(CilOperation.Nop).Label("end").Load(1).Op(CilOperation.Pop),
            "used right after a test of nothing" => Maybe().Load(1).Branch(CilOperation.BranchIfFalse, "end").Label("end").Load(1).Op(CilOperation.Pop),
            "tested elsewhere" => Unless(Maybe().Load(1).Branch(CilOperation.BranchIfFalse, "end"), "end").Load(1).Op(CilOperation.Pop).Label("end"),
            "made after it is held" => Clear(new CilBuilder()).Copy(0, 1).New(0).Load(1).Op(CilOperation.Pop),
            // while (...) { made = new(); if (held != null) use(held); held = made; }
            "held since the time before" => Unless(Clear(new CilBuilder()).Label("again").New(0).Load(1).Branch(CilOperation.BranchIfFalse, "hold")
                .Load(1).Op(CilOperation.Pop).Label("hold").Copy(0, 1), "again"),
            // while (...) { held = made; use(held); held = null; made = new(); }: null the first time.
            "held before it is made" => Unless(Clear(Clear(new CilBuilder()).Label("again").Copy(0, 1).Load(1).Op(CilOperation.Pop)).New(0), "again"),
            "held at its start" => Unless(new CilBuilder().New(0), "test").Copy(0, 1).Load(0).Op(CilOperation.Pop).Op(CilOperation.LoadNull)
                .Local(CilOperation.StoreLocal, 1).Label("test").Load(1).Branch(CilOperation.BranchIfFalse, "end").Label("end"),
            _ => Clear(made).Copy(0, 1).Branch(CilOperation.Branch, "end").Load(1).Op(CilOperation.Pop).Label("end"),
        }).Return());

        Assert.Same(body, Rewrite(body));
    }

    // if (held != null) goto use; try { } finally { } use: ..., where the finally comes to the use with null.
    [Fact]
    public void AUseAFinallyLeadsToAsWellStays()
    {
        var code = Unless(Clear(new CilBuilder().New(0)), "test").Copy(0, 1).Label("test").Load(1).Branch(CilOperation.BranchIfTrue, "use")
            .Label("try").Branch(CilOperation.Leave, "use").Label("finally").Op(CilOperation.EndFinally).Label("use").Load(1).Op(CilOperation.Pop).Return();
        var body = Body(code, new CilExceptionRegion(CilExceptionRegionKind.Finally, 10, 1, 11, 1, null, null));

        Assert.Equal([CilOperation.Leave, CilOperation.EndFinally], body.Instructions.AsSpan(10, 2).ToArray().Select(static instruction => instruction.Operation));
        Assert.Same(body, Rewrite(body));
    }

    // It alone may keep the object while a pointer into it is used.
    [Fact]
    public void APinnedLocalStays()
    {
        var body = Body(Clear(new CilBuilder().New(0)).Copy(0, 1).Load(1).Op(CilOperation.Pop).Return()) with { PinnedLocals = [1] };

        Assert.Same(body, Rewrite(body));
    }

    // The address of a struct's field is no object.
    [Fact]
    public void AnAddressStays()
    {
        var body = Body(Clear(new CilBuilder().New(0)).Copy(0, 1).Load(1).Op(CilOperation.Pop).Return());
        body = body with { Locals = body.Locals.SetItem(1, CliValueKind.ManagedAddress) };

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void AMethodTooLargeToFollowIsLeft()
    {
        var body = Body(Clear(new CilBuilder().New(0)).Copy(0, 1).Load(1).Op(CilOperation.Pop).Return());

        Assert.NotEmpty(Finder.Find(body));
        Assert.Empty(new NullOrObjectLocalFinder(Reader, Graphs, Dominance, Reach, new Unresolved(), new MadeWhileHeldDecider()).Find(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalRewriter(null!, new Calls()));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalRewriter(Finder, null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(null!));
        Assert.Throws<ArgumentNullException>(() => Reader.Read(null!));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalReader(null!, Uses, New));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalReader(Entries, null!, New));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalReader(Entries, Uses, null!));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(null!, Graphs, Dominance, Reach, Reaching, new MadeWhileHeldDecider()));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(Reader, null!, Dominance, Reach, Reaching, new MadeWhileHeldDecider()));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(Reader, Graphs, null!, Reach, Reaching, new MadeWhileHeldDecider()));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(Reader, Graphs, Dominance, null!, Reaching, new MadeWhileHeldDecider()));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(Reader, Graphs, Dominance, Reach, null!, new MadeWhileHeldDecider()));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(Reader, Graphs, Dominance, Reach, Reaching, null!));
    }

    private sealed class Constructions : IReplaceableConstructionReader
    {
        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction.Operation == CilOperation.NewObject ? new(Pair, Constructor(1), []) : null;
    }

    // Every virtual call right after a load of the object reaches Target.
    private sealed class Calls : IHeldObjectCallReader
    {
        internal static readonly MethodInstanceModel Target = Method(3, "Dispose", isStatic: false, Pair);

        public IReadOnlyDictionary<int, MethodInstanceModel> Read(CilMethodBody body, NullOrObjectLocal local) => local.Objects
            .Where(load => body.Instructions[load + 1].Operation == CilOperation.CallVirtual).ToDictionary(static load => load + 1, static _ => Target);
    }

    private sealed class Unresolved : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots) => null;
    }
}
