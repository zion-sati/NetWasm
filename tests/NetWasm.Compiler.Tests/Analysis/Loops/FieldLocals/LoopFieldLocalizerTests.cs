// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class LoopFieldLocalizerTests
{
    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void TheLoopReadsTheFieldFromALocal(string shape)
    {
        var (write, locals, expected) = Cases[shape];
        var body = Body(code => write(code).Int(0).Return());

        var rewritten = Localizer().Rewrite(body);

        var code = Render(rewritten);
        Assert.All(expected, part => Assert.Contains(part, code, StringComparison.Ordinal));
        Assert.Equal(body.Locals.Length + locals, rewritten.Locals.Length);
        Assert.Equal(rewritten.Locals, rewritten.LocalSignatureTypes.Select(static type => type.StackKind));
        Stacks.Validate(Graphs.Build(rewritten));
    }

    // count++, with a call on an arm: every store goes to the object, and the call's fields are read again.
    [Fact]
    public void TheLoopReadsTheFieldsOfAnObjectTheMethodMadeFromLocals()
    {
        var body = ObjectBody(static code => code.New(Make).Set(6)
            .Loop(2, static inner => inner.Get(6).Get(6).Read(Stock).Int(1).Op(CilOperation.Add).Write(Stock).Get(6).Read(Goods).Drop()
                .Maybe(static arm => arm.Get(6).Call(Fill))).Get(6).Call(Stash).Int(0).Return());

        var rewritten = ObjectLocalizer().Rewrite(body);

        const string Goods9 = "LoadLocal:6 LoadField:goods StoreLocal:9", Stock8 = "LoadLocal:6 LoadField:stock StoreLocal:8";
        var code = Render(rewritten);
        Assert.Contains($"StoreLocal:2 {Goods9} {Stock8} Branch>", code, StringComparison.Ordinal);
        Assert.Contains("LoadLocal:6 LoadLocal:6 Pop LoadLocal:8 LoadInt32 Add Duplicate StoreLocal:8 StoreField:stock", code, StringComparison.Ordinal);
        Assert.Contains($"Call {Stock8} {Goods9} LoadLocal:2", code, StringComparison.Ordinal);
        Assert.Equal([CliValueKind.I4, CliValueKind.ManagedReference], rewritten.Locals[8..]);
        Stacks.Validate(Graphs.Build(rewritten));
        // Each kind has a localizer of its own.
        Assert.Same(body, Localizer().Rewrite(body));
    }

    // The store ahead of the call needs two slots over the three that the call finds taken.
    [Fact]
    public void TheStackGrowsForTheStoreAheadOfACall()
    {
        var body = Body(static code => code.Loop(2, static inner => Bump(inner)
            .Maybe(static arm => arm.Get(3).Get(3).Of(0).Call(Harmless).Drop().Drop())).Int(0).Return());

        Assert.Equal(5, Localizer().Rewrite(body with { MaxStack = 3 }).MaxStack);
    }

    public static TheoryData<string> Others() => [.. Unchanged.Keys];

    [Theory]
    [MemberData(nameof(Others))]
    public void ABodyWithNoSuchLoopStaysAsItIs(string shape)
    {
        var body = Body(code => Unchanged[shape](code).Int(0).Return());

        Assert.Same(body, Localizer().Rewrite(body));
    }

    [Fact]
    public void NothingChangesWhenDisabled()
    {
        var body = Body(static code => code.Loop(2, Bump).Int(0).Return());

        Assert.Same(body, Localizer(enabled: false).Rewrite(body));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var (layouts, loops) = (new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder());
        var fields = new LoopFieldFinder(Paths, new AccessedFieldReader(Fields),
            new RareLoopInstructionFinder(new SkippableLoopInstructionFinder(new LoopExitFinder())),
            new CaughtInstructionFinder(), new FieldWriteBackFinder(Paths));
        var writer = new LoopFieldWriter(new StackDepthFitter(Graphs, Stacks));

        Assert.Throws<ArgumentNullException>(() => new LoopFieldLocalizer(null!, loops, Methods, fields, EveryLoopFieldSelector.Instance, writer, CilOperation.LoadLocalAddress, true));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldLocalizer(layouts, null!, Methods, fields, EveryLoopFieldSelector.Instance, writer, CilOperation.LoadLocalAddress, true));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldLocalizer(layouts, loops, null!, fields, EveryLoopFieldSelector.Instance, writer, CilOperation.LoadLocalAddress, true));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldLocalizer(layouts, loops, Methods, null!, EveryLoopFieldSelector.Instance, writer, CilOperation.LoadLocalAddress, true));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldLocalizer(layouts, loops, Methods, fields, EveryLoopFieldSelector.Instance, null!, CilOperation.LoadLocalAddress, true));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldLocalizer(layouts, loops, Methods, fields, null!, writer, CilOperation.LoadLocalAddress, true));
        Assert.Throws<ArgumentNullException>(() => Localizer().Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldWriter(null!));
        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, []));
        Assert.Throws<ArgumentNullException>(() => writer.Write(Body(static code => code.Int(0).Return()), null!));
    }

    private static ILoopStoreForwarder Localizer(bool enabled = true) =>
        Localizer(new AddressedStructFinder(), CilOperation.LoadLocalAddress, CilOperation.LoadLocalAddress, enabled);

    private static ILoopStoreForwarder ObjectLocalizer() => Localizer(Objects, CilOperation.NewObject, CilOperation.LoadLocal, enabled: true);

    private static ILoopStoreForwarder Localizer(ILoopFieldOwnerFinder owners, CilOperation source, CilOperation push, bool enabled) =>
        LoopFieldLocalizerFactory.Create(Graphs, Stacks, Uses, new PassedAddressResolver(Keepers(Callees), Outlived, new ArgumentTypeReader()),
            owners, source, push, Fields, Fields, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(),
            new HandlerInstructionFinder(), new SkippableLoopInstructionFinder(new LoopExitFinder()), EveryLoopFieldSelector.Instance,
            new LoopFieldWriter(new StackDepthFitter(Graphs, Stacks)), enabled);

    private static CilBuilder Bump(CilBuilder code) => code.Of(0).Of(0).Read(Count).Int(1).Op(CilOperation.Add).Write(Count);

    private const string Load = "LoadLocalAddress:0 LoadField:count StoreLocal:6";
    private const string Store = "LoadLocalAddress:0 LoadLocal:6 StoreField:count";

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, int Locals, string[] Expected)> Cases = new()
    {
        ["a field read"] = (static code => code.Loop(2, static inner => inner.Of(0).Read(Count).Drop()), 1,
            [$"StoreLocal:2 {Load} Branch>14 LoadLocalAddress:0 Pop LoadLocal:6 Pop LoadLocal:2", "BranchIfLessThanSigned>6 LoadInt32 Return"]),
        ["an inner field read"] = (static code => code.Loop(2, static inner => inner.Of(0).Inner(Segment).Read(Length).Drop()), 1,
            ["LoadLocalAddress:0 LoadFieldAddress:segment LoadField:length StoreLocal:6 Branch>",
                "LoadLocalAddress:0 LoadFieldAddress:segment Pop LoadLocal:6 Pop"]),
        ["a field written at the end"] = (static code => code.Loop(2, Bump), 1,
            [$"{Load} Branch>", "Pop LoadLocal:6 LoadInt32 Add StoreLocal:6 Pop LoadLocal:2", $"BranchIfLessThanSigned>6 {Store} LoadInt32 Return"]),
        ["a field written ahead of a call"] = (static code => code.Loop(2, static inner => Bump(inner).Maybe(static arm => arm.Of(0).Call(Harmless))),
            1, [$"LoadLocalAddress:0 {Store} Call {Load} LoadLocal:2", $"BranchIfLessThanSigned>6 {Store} LoadInt32 Return"]),
        ["a field written by each store"] = (static code => code.Loop(2, static inner => Bump(inner).Argument(0)
            .Branch(CilOperation.BranchIfTrue, "out")).Label("out"), 1, ["Add Duplicate StoreLocal:6 StoreField:count",
                "BranchIfLessThanSigned>6 LoadInt32 Return"]),
        ["two loops"] = (static code => code.Loop(2, static inner => inner.Of(0).Read(Count).Drop())
            .Loop(3, static inner => inner.Of(1).Read(Count).Drop()), 2,
            ["LoadLocalAddress:0 LoadField:count StoreLocal:7 Branch>", "LoadLocalAddress:1 LoadField:count StoreLocal:6 Branch>"]),
        ["a loop in a loop"] = (static code => code.Loop(3, static outer => outer.Of(0).Read(Count).Drop()
            .Loop(2, static inner => inner.Of(0).Read(Count).Drop())), 1,
            ["StoreLocal:3 Branch>", $"LoadLocalAddress:0 LoadField:count Pop LoadInt32 StoreLocal:2 {Load} Branch>"]),
        ["an inner loop that gains nothing"] = (static code => code.Loop(3, static outer => outer.Of(0).Read(Count).Drop()
            .Loop(2, static inner => inner.Of(1).Read(Segment).Drop())), 1, [$"StoreLocal:3 {Load} Branch>"]),
    };

    private static readonly Dictionary<string, Func<CilBuilder, CilBuilder>> Unchanged = new()
    {
        ["no branch"] = static code => code.Of(0).Read(Count).Drop(),
        ["no address"] = static code => code.Loop(2, static inner => inner.Get(0).Drop()),
        ["no struct"] = static code => code.Loop(2, static inner => inner.Of(3).Drop()),
        ["a field changed on every iteration"] = static code => code.Loop(2, static inner => inner.Of(0).Read(Count).Drop().Of(0).Call(Harmless)),
    };
}
