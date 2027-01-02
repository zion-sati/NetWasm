// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static ReadHoistingTestSupport;
using Code = (CilOperation Operation, CilOperand Operand);

// Over `br 7; nop; ldsfld shared; pop; ldarg.0; ldfld item; pop; [test] ldarg.0; ldfld count; pop; ldarg.1; brtrue 1;
// ret` with hand-built runs and a scripted anticipation: which candidate runs move, in which order.
public sealed class HoistableReadSelectorTests
{
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Fixture, "Fixture", "Other", false);
    private static readonly string HolderName = Holder.CanonicalName;
    private static readonly string OtherName = Other.CanonicalName;
    private static readonly Code ReadOther = (CilOperation.LoadStaticField, new CilOperand.FieldInstance(new(
        new FieldDefinitionModel(new(Fixture, 0x04000009), new(Fixture, 0x02000003), "other", CliValueKind.I4, true) { SignatureType = I4 },
        Other, I4)));

    // h.count in the test, h.item and the static in the body.
    private static readonly InvariantRun TestRun = Run(7, 8, receivers: [(true, 0)]);
    private static readonly InvariantRun ItemRun = Run(4, 5, receivers: [(true, 0)]);
    private static readonly InvariantRun SharedRun = Run(2, 2, statics: [HolderName]);

    [Fact]
    public void TheTestsRunsMoveFirstAndTheAnticipationSeesWhatMoved()
    {
        var proofs = new Proofs(7, 4);

        Assert.Equal([TestRun, ItemRun], Select([ItemRun, TestRun], proofs));
        Assert.Equal([(7, ""), (4, "7")], proofs.Asked);
    }

    // A run that runs first on every entry and may run a type initializer moves when its static reads come before
    // every field read; a static read after a field read, in the run or in one moved before it, keeps it in the loop.
    [Fact]
    public void AnAnticipatedRunThatMayInitializeMovesOnlyWhenItsStaticsAreReadFirst()
    {
        Assert.Equal([SharedRun], Select([SharedRun], new Proofs(2)));
        Assert.Equal([TestRun], Select([TestRun, SharedRun], new Proofs(7, 2)));

        // h.count + shared: the static after the field.
        var (body, loop) = Loop([Arg(0), ReadCount, Op(CilOperation.Pop)], [Arg(0), ReadCount, ReadShared, Op(CilOperation.Add),
            Op(CilOperation.Pop)]);
        var fieldFirst = Run(2, 5, statics: [HolderName], receivers: [(true, 0)]);
        Assert.Empty(Select([fieldFirst], new Proofs(2), method: Method(body), loop: loop));

        // other, then h.count + shared of an initialized type: the field comes before the static only of a type already
        // initialized.
        (body, loop) = Loop([Arg(0), ReadCount, Op(CilOperation.Pop)], [ReadOther, Arg(0), ReadCount, ReadShared, Op(CilOperation.Add),
            Op(CilOperation.Add), Op(CilOperation.Pop)]);
        var initialized = Run(2, 7, statics: [OtherName, HolderName], receivers: [(true, 0)]);
        Assert.Equal([initialized], Select([initialized], new Proofs(2), method: Method(body), loop: loop,
            inherited: new HoistedReadFacts([], [HolderName])));
    }

    // A run nothing proves runs first moves, from the body or the test, only when it initializes nothing, its receivers are
    // known not null and declared as their fields' types, and every iteration that goes on runs it.
    [Theory]
    [InlineData("moves", true)]
    [InlineData("in the test", true)]
    [InlineData("rare in the test", false)]
    [InlineData("initializes", false)]
    [InlineData("untyped", false)]
    [InlineData("receiver may be null", false)]
    [InlineData("rare", false)]
    [InlineData("reads an element", false)]
    public void AnUnanticipatedRunMovesWhenItCannotThrowAndEveryIterationRunsIt(string shape, bool moves)
    {
        var run = shape switch
        {
            "in the test" or "rare in the test" => TestRun,
            "initializes" => SharedRun,
            "untyped" => ItemRun with { Typed = false },
            "receiver may be null" => ItemRun with { Receivers = [(true, 1)] },
            // Its receiver is known not null, as an enclosing loop's read showed, but its index may be out of bounds.
            "reads an element" => ItemRun with { ReadsElements = true },
            _ => ItemRun,
        };
        var (body, loop) = Shape();
        var method = shape switch
        {
            "rare" => Method(body, skippable: new RareAt(4)),
            "rare in the test" => Method(body, skippable: new RareAt(7)),
            _ => Method(body),
        };

        List<InvariantRun> expected = moves ? [run] : [];
        Assert.Equal(expected, Select([run], new Proofs(), method: method, loop: loop, inherited: new HoistedReadFacts([(true, 0)], [])));
    }

    // d[i][j] = s[i][j] (Array2): d's row is used last, by the store, and s's first, by its element read, but they run d's
    // first. Asked in the order they run, d's moves and then s's runs first too; asked as used, s's would come after d's
    // read, which may throw.
    [Fact]
    public void RunsAreAskedForInTheOrderTheyRun()
    {
        var (body, loop) = Loop([Arg(1), Op(CilOperation.Pop)], [Local(CilOperation.LoadLocal, 0), Arg(1),
            Op(CilOperation.LoadArrayElementReference), Arg(1), Local(CilOperation.LoadLocal, 1), Arg(1),
            Op(CilOperation.LoadArrayElementReference), Op(CilOperation.Pop), Op(CilOperation.Pop), Op(CilOperation.Pop)]);
        var destination = Elements(2, 4);
        var source = Elements(6, 8);

        var moved = new HoistableReadSelector(new AnticipatedReadProver(), new Entry(true), new Facts())
            .Select(Method(body), loop, [source, destination], new LoopReadEffects(), HoistedReadFacts.None);

        Assert.Equal([destination, source], moved);
    }

    // An element read that runs first on every entry moves; an element read before a static read of a type no moved read
    // initialized keeps the static's run in the loop, as the initializer may store to the element.
    [Fact]
    public void AnAnticipatedElementReadMovesAndCountsAsAReadBeforeAnInitializer()
    {
        var element = Elements(4, 5);
        Assert.Equal([element], Select([element], new Proofs(4)));

        var (body, loop) = Loop([Arg(0), ReadCount, Op(CilOperation.Pop)], [Local(CilOperation.LoadLocal, 0), Arg(1),
            Op(CilOperation.LoadArrayElementReference), ReadShared, Op(CilOperation.Pop), Op(CilOperation.Pop)]);
        var readThenStatic = Elements(2, 5) with { Statics = [HolderName] };
        Assert.Empty(Select([readThenStatic], new Proofs(2), method: Method(body), loop: loop));

        // A moved element read, then a run that may initialize a type: the initializer would come after the read.
        (body, loop) = Loop([Arg(0), ReadCount, Op(CilOperation.Pop)], [Local(CilOperation.LoadLocal, 0), Arg(1),
            Op(CilOperation.LoadArrayElementReference), Op(CilOperation.Pop), ReadShared, Op(CilOperation.Pop)]);
        var first = Elements(2, 4);
        Assert.Equal([first], Select([first, Run(6, 6, statics: [HolderName])], new Proofs(2, 6), method: Method(body), loop: loop));
    }

    // h.item[i] where nothing proves it runs first: the element read stays, as its index may be out of bounds, but h.item,
    // which cannot throw once h is known not null, moves on its own; a constant operand is not worth moving. A run that
    // reads no element and may not move leaves its operands where they are.
    [Fact]
    public void AnElementReadThatMayNotMoveLeavesItsOperandsToMove()
    {
        var known = new HoistedReadFacts([(true, 0)], []);
        var element = Elements(4, 7) with { Receivers = [(true, 0)], Operands = [ItemRun, InvariantRun.Leaf(6, I4)] };
        Assert.Equal([ItemRun], Select([element], new Proofs(), inherited: known));

        var untyped = Run(4, 7, receivers: [(true, 0)]) with { Typed = false, Operands = [ItemRun] };
        Assert.Empty(Select([untyped], new Proofs(), inherited: known));
    }

    // A static access no moved read initialized may run an initializer that stores to any element.
    [Fact]
    public void AStaticAccessNoMovedReadInitializedKeepsTheElementReads()
    {
        var effects = new LoopReadEffects();
        effects.StaticTypes.Add(HolderName);

        Assert.Empty(Select([Elements(4, 5)], new Proofs(4), effects: effects));
    }

    // A field read that did not throw found its slot not null: a later run of the same slot may move.
    [Fact]
    public void AMovedRunsReceiversAreKnownNotNullForTheRunsAfterIt() =>
        Assert.Equal([TestRun, ItemRun], Select([ItemRun, TestRun], new Proofs(7)));

    // A static access in the loop that no moved read initialized may run an initializer that stores to any field: the
    // runs that read fields stay, the others move; once a moved read initialized it, they move.
    [Fact]
    public void AStaticAccessNoMovedReadInitializedKeepsTheFieldReads()
    {
        var constant = Run(3, 3, readsFields: false);
        var effects = new LoopReadEffects();
        effects.StaticTypes.Add(HolderName);

        Assert.Equal([constant], Select([TestRun, constant], new Proofs(7, 3), effects: effects));

        // A test of shared + h.count: the static's read moves first and initializes its type.
        var (body, loop) = Loop([ReadShared, Arg(0), ReadCount, Op(CilOperation.Add)]);
        var shared = Run(2, 2, statics: [HolderName]);
        var count = Run(3, 4, receivers: [(true, 0)]);
        Assert.Equal([shared, count], Select([shared, count], new Proofs(2, 3), method: Method(body), loop: loop, effects: effects));
    }

    // A body run the anticipation proves from the body's start moves as a test run does only in a loop whose test passes
    // on entry, asked once for the loop; elsewhere the body's own rules hold, here that an untyped read stays.
    [Fact]
    public void ABodyRunRunsFirstOnlyInALoopWhoseTestPassesOnEntry()
    {
        var item = ItemRun with { Typed = false };
        var entered = new Entry(true);
        var proofs = new Proofs(7, 4);
        Assert.Equal([TestRun, item], Select([item, SharedRun, TestRun], proofs, entry: entered));
        Assert.Equal([7, 1, 1], proofs.Regions);
        Assert.Equal(1, entered.Asked);

        var notEntered = new Entry(false);
        var unproven = new Proofs(7, 4);
        Assert.Equal([TestRun], Select([item, TestRun], unproven, entry: notEntered));
        Assert.Equal([7], unproven.Regions);
        Assert.Equal(1, notEntered.Asked);

        var unasked = new Entry(true);
        Assert.Equal([TestRun], Select([TestRun], new Proofs(7), entry: unasked));
        Assert.Equal(0, unasked.Asked);
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        var (body, loop) = Shape();
        var method = Method(body);
        var selector = new HoistableReadSelector(new Proofs(), new Entry(true), new Facts());
        Assert.Throws<ArgumentNullException>(() => new HoistableReadSelector(null!, new Entry(true), new Facts()));
        Assert.Throws<ArgumentNullException>(() => new HoistableReadSelector(new Proofs(), null!, new Facts()));
        Assert.Throws<ArgumentNullException>(() => new HoistableReadSelector(new Proofs(), new Entry(true), null!));

        Assert.Throws<ArgumentNullException>(() => selector.Select(null!, loop, [], new(), HoistedReadFacts.None));
        Assert.Throws<ArgumentNullException>(() => selector.Select(method, loop, null!, new(), HoistedReadFacts.None));
        Assert.Throws<ArgumentNullException>(() => selector.Select(method, loop, [], null!, HoistedReadFacts.None));
        Assert.Throws<ArgumentNullException>(() => selector.Select(method, loop, [], new(), null!));
    }

    private static (CilMethodBody Body, RoslynLoop Loop) Shape() =>
        Loop([Arg(0), ReadCount], [ReadShared, Op(CilOperation.Pop), Arg(0), ReadItem, Op(CilOperation.Pop)]);

    // The loop's test passes on entry unless an entry prover says otherwise.
    private static List<InvariantRun> Select(List<InvariantRun> candidates, Proofs proofs, ReadHoistingMethod? method = null,
        RoslynLoop? loop = null, LoopReadEffects? effects = null, HoistedReadFacts? inherited = null, Entry? entry = null)
    {
        var (body, shape) = Shape();
        return new HoistableReadSelector(proofs, entry ?? new Entry(true), new Facts()).Select(method ?? Method(body), loop ?? shape,
            candidates, effects ?? new LoopReadEffects(), inherited ?? HoistedReadFacts.None);
    }

    private static InvariantRun Run(int start, int end, string[]? statics = null, (bool, int)[]? receivers = null, bool readsFields = true) =>
        new(start, end, I4, [.. statics ?? []], [.. receivers ?? []], Height: 1, Worth: true, ReadsFields: readsFields, Typed: true);

    // A run that reads an array element and no field.
    private static InvariantRun Elements(int start, int end) => Run(start, end, readsFields: false) with { ReadsElements = true };

    // Proves the runs that start at the given instructions; records each start asked for, with the runs moved so far,
    // and the start of the region each was asked in.
    private sealed class Proofs(params int[] proven) : IAnticipatedReadProver
    {
        public List<(int Start, string Moved)> Asked { get; } = [];

        public List<int> Regions { get; } = [];

        public bool Proves(MethodBranchLayout layout, RoslynLoop loop, int start, AnticipationProgress progress)
        {
            Asked.Add((start, string.Join(",", progress.Moved.Keys)));
            Regions.Add(progress.Start);
            return proven.Contains(start);
        }
    }

    // Whether the loop's test passes on entry, counting the times it is asked.
    private sealed class Entry(bool enters) : ILoopEntryProver
    {
        public int Asked { get; private set; }

        public bool Enters(CilMethodBody body, MethodBranchLayout layout, RoslynLoop loop)
        {
            Asked++;
            return enters;
        }
    }

    // The instruction an iteration may skip.
    private sealed class RareAt(int index) : ISkippableLoopInstructionFinder
    {
        public bool[] Find(MethodBranchLayout layout, bool[] handlers, RoslynLoop loop) =>
            [.. Enumerable.Range(loop.Jump + 1, loop.End - loop.Jump).Select(instruction => instruction == index)];
    }
}
