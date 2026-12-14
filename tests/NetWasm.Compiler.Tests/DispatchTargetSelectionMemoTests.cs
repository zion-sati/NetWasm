// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A bound's selection of a slot use's targets carries over to the next reduction round only when the round's list is
// the same, and is rebuilt from the round's own list; a list that changed, a bound not selected, or a slot use a round
// skipped is selected afresh.
public sealed class DispatchTargetSelectionMemoTests
{
    private static readonly CliTypeIdentity Shape = Type("Shape");
    private static readonly DispatchSlot Area = new(CilOperation.CallVirtual, "Shape::Area");

    [Fact]
    public void AnEqualListReusesEachBoundsSelectionFromThisRoundsOwnTargets()
    {
        var memo = new DispatchTargetSelectionMemo();
        var first = Targets("Circle", "Square", "Triangle");
        memo.BeginRound();
        memo.Record(Area, Shape, first, [first[0], first[2]]);
        memo.EndRound();

        var second = Targets("Circle", "Square", "Triangle");
        memo.BeginRound();
        Assert.True(memo.TryReuse(Area, Shape, second, out var reused));

        Assert.Equal(2, reused.Length);
        Assert.Same(second[0], reused[0]);
        Assert.Same(second[2], reused[1]);
    }

    // Each on its own memo: a changed list drops the slot use's selections, so a bound asked after it would miss for
    // that reason instead.
    [Fact]
    public void AChangedListOrAnUnselectedBoundIsSelectedAfresh()
    {
        Assert.False(RecordedLastRound().TryReuse(Area, Shape, Targets("Circle", "Square"), out _));
        Assert.False(RecordedLastRound().TryReuse(Area, Type("Square"), Targets("Circle", "Square", "Triangle"), out _));

        static DispatchTargetSelectionMemo RecordedLastRound()
        {
            var memo = new DispatchTargetSelectionMemo();
            var first = Targets("Circle", "Square", "Triangle");
            memo.BeginRound();
            memo.Record(Area, Shape, first, [first[1]]);
            memo.EndRound();
            memo.BeginRound();
            return memo;
        }
    }

    [Fact]
    public void ASlotUseARoundDoesNotHaveIsForgotten()
    {
        var memo = new DispatchTargetSelectionMemo();
        var first = Targets("Circle", "Square");
        memo.BeginRound();
        memo.Record(Area, Shape, first, [first[0]]);
        memo.EndRound();
        memo.BeginRound();
        memo.EndRound();

        memo.BeginRound();
        Assert.False(memo.TryReuse(Area, Shape, Targets("Circle", "Square"), out _));
    }

    [Fact]
    public void AnUnboundedSelectionIsTheRoundsWholeList()
    {
        var memo = new DispatchTargetSelectionMemo();
        var first = Targets("Circle", "Square");
        memo.BeginRound();
        memo.Record(Area, null, first, first);
        memo.EndRound();

        var second = Targets("Circle", "Square");
        memo.BeginRound();
        Assert.True(memo.TryReuse(Area, null, second, out var reused));
        Assert.Equal(second, reused);
    }

    [Fact]
    public void ASelectionThatIsNotASubsequenceOfItsListFails()
    {
        var memo = new DispatchTargetSelectionMemo();
        var list = Targets("Circle", "Square");
        memo.BeginRound();

        Assert.Throws<InvalidOperationException>(() =>
            memo.Record(Area, Shape, list, [Targets("Triangle")[0]]));
    }

    // Asked again in the round that recorded it, with another list: an equal one reuses the selection, rebuilt from that
    // list, and a changed one is selected afresh.
    [Fact]
    public void ASlotUseAskedAgainInItsRoundWithAnotherListComparesTheLists()
    {
        var memo = new DispatchTargetSelectionMemo();
        var first = Targets("Circle", "Square", "Triangle");
        memo.BeginRound();
        memo.Record(Area, Shape, first, [first[1]]);

        var equal = Targets("Circle", "Square", "Triangle");
        Assert.True(memo.TryReuse(Area, Shape, equal, out var reused));
        Assert.Same(equal[1], Assert.Single(reused));
        Assert.False(memo.TryReuse(Area, Shape, Targets("Circle", "Triangle"), out _));
    }

    // Verifying, a reused selection must be the fresh one, target for target.
    [Fact]
    public void ConfirmingAReusedSelectionFailsWhereAFreshOneDiffers()
    {
        var list = Targets("Circle", "Square");

        DispatchTargetSelectionMemo.Confirm(Area, Shape, [list[0]], [list[0]]);
        var failure = Assert.Throws<InvalidOperationException>(() =>
            DispatchTargetSelectionMemo.Confirm(Area, Shape, [list[0]], [list[1]]));
        Assert.Contains("bound [Test]Test.Shape", failure.Message, StringComparison.Ordinal);
        Assert.Contains("bound none", Assert.Throws<InvalidOperationException>(() =>
            DispatchTargetSelectionMemo.Confirm(Area, null, list, [list[1]])).Message, StringComparison.Ordinal);
    }

    // In round 1 Make still allocates D2a, so the site whose receivers are D2s selects D2 and D2a from Base.F's
    // targets; the fold of the never-written Switch.On removes that allocation, so round 2's list for Base.F is shorter
    // and the site's selection is made afresh: D2 alone. Every test compile verifies each carried-over selection.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ASlotUseWhoseTargetsARoundRemovedIsSelectedAgain(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("DispatchSelectionAcrossRounds", """
            using System.Runtime.CompilerServices;

            public abstract class Base { public abstract int F(); }
            public class D1 : Base { public override int F() => 1; }
            public class D2 : Base { public override int F() => 2; }
            public sealed class D2a : D2 { public override int F() => 20; }

            public static class Switch
            {
                // Nothing writes it, so the reductions fold its reads to false.
                public static bool On;
            }

            public static class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static D2 Make() => Switch.On ? new D2a() : new D2();

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Call(D2 value) => value.F();

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Other(Base value) => value.F();

                public static int Run(int input) => Call(Make()) * 10 + Other(new D1()) + input;
            }
            """);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: optimization)
        {
            VerifyRoundReuse = true,
        });

        var caller = result.Program.Methods.Values.Single(static body => body.Method.Definition.LoopTwinOf is null && body.Method.Definition.Name == "Call");
        var call = Assert.Single(result.Program.DispatchCallSites.Values,
            site => site.Caller == caller.Method.CanonicalName && site.Declaration.Definition.Name == "F");
        Assert.DoesNotContain(call.Targets, static target => target.ReceiverType.CanonicalName.EndsWith("D2a",
            StringComparison.Ordinal));
        Assert.DoesNotContain(result.Program.AllocatedTypes,
            static type => type.CanonicalName.EndsWith("D2a", StringComparison.Ordinal));
        Assert.Equal(21 + 3, CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3,
            WasmTarget.Wasm32, result.StaticDataEnd));
    }

    private static ImmutableArray<DispatchTargetModel> Targets(params string[] receivers) =>
        [.. receivers.Select(static receiver => new DispatchTargetModel(Type(receiver), Method(receiver)))];

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(new("Test"), "Test", name, false);

    private static MethodInstanceModel Method(string receiver) => new(
        new(new(new("Test"), 0x06000001), new EntityKey(new("Test"), 0x02000001), "Area", false, null!, 0)
        {
            IsVirtual = true,
        },
        Type(receiver), [], null!);
}
