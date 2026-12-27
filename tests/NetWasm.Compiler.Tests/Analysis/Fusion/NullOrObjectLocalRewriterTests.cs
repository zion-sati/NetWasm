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
    private static readonly NullOrObjectLocalFinder Finder = new(Reader, Graphs, Dominance, Reach, Reaching);

    private static CilMethodBody Rewrite(CilMethodBody body) => new NullOrObjectLocalRewriter(Finder).Rewrite(body);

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
        "held since the time before", "held at its start", "in code nothing reaches",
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
        Assert.Empty(new NullOrObjectLocalFinder(Reader, Graphs, Dominance, Reach, new Unresolved()).Find(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(null!));
        Assert.Throws<ArgumentNullException>(() => Reader.Read(null!));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalReader(null!, Uses, New));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalReader(Entries, null!, New));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalReader(Entries, Uses, null!));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(null!, Graphs, Dominance, Reach, Reaching));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(Reader, null!, Dominance, Reach, Reaching));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(Reader, Graphs, null!, Reach, Reaching));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(Reader, Graphs, Dominance, null!, Reaching));
        Assert.Throws<ArgumentNullException>(() => new NullOrObjectLocalFinder(Reader, Graphs, Dominance, Reach, null!));
    }

    private sealed class Constructions : IReplaceableConstructionReader
    {
        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction.Operation == CilOperation.NewObject ? new(Pair, Constructor(1), []) : null;
    }

    private sealed class Unresolved : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots) => null;
    }
}
