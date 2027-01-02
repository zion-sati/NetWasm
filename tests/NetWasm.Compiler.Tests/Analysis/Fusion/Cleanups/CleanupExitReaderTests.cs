// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static CleanupFixtures;
using static ObjectReplacementFixtures;

public sealed class CleanupExitReaderTests
{
    private static CleanupExitReader Reader(NamedBodies bodies) => new(bodies, new PassedUses(bodies), new InstanceFieldReader(),
        new ControlFlowGraphBuilderFactory().Create(), new NonThrowingInstructionClassifier());

    // The numbers, ? for unknown, or "refused".
    private static string Exits(CilMethodBody dispose, params (MethodInstanceModel, CilMethodBody)[] others) =>
        Reader(new([(Dispose, dispose), .. others])).Read(Dispose, Pair, First.Definition.Key) is { } values
            ? string.Join(" ", values.Order().Select(static value => value?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "?"))
            : "refused";

    private static string Exits(CilBuilder code, params CilExceptionRegion[] regions) => Exits(Body(code, regions));

    [Fact]
    public void AMethodThatStoresNothingLeavesWhatWasThere() => Assert.Equal("?", Exits(new CilBuilder().Return()));

    [Fact]
    public void ANumberStoredBeforeAnythingCanThrowIsLeft()
    {
        Assert.Equal("-1", Exits(new CilBuilder().StoreState(-1).Call(Seen).Return()));
        Assert.Equal("-2 -1", Exits(new CilBuilder().StoreState(-1).Call(Seen).StoreState(-2).Return()));
        // Until the store the field holds what it did.
        Assert.Equal("? -1", Exits(new CilBuilder().Call(Seen).StoreState(-1).Return()));
    }

    // Reading and clearing the object's own fields throws nothing.
    [Fact]
    public void AccessesToTheObjectThrowNothing() => Assert.Equal("-1", Exits(new CilBuilder()
        .LoadState().Op(CilOperation.Pop).Op(CilOperation.Nop)
        .This().Op(CilOperation.LoadNull).Access(CilOperation.StoreField, Second)
        .This().Access(CilOperation.LoadFieldAddress, Second).Op(CilOperation.InitializeObject)
        .StoreState(-1).Return()));

    [Fact]
    public void AccessesToAnythingElseMayThrow()
    {
        static CilBuilder Then(CilBuilder code) => code.StoreState(-1).Return();
        Assert.Equal("? -1", Exits(Then(new CilBuilder().Load(0).Access(CilOperation.LoadField, Second).Op(CilOperation.Pop))));
        Assert.Equal("? -1", Exits(Then(new CilBuilder().Load(0).Op(CilOperation.LoadNull).Access(CilOperation.StoreField, Second))));
        Assert.Equal("? -1", Exits(Then(new CilBuilder().This().Load(0).Access(CilOperation.StoreField, Second))));
        Assert.Equal("? -1", Exits(Then(new CilBuilder().Load(0).Access(CilOperation.LoadFieldAddress, Second).Op(CilOperation.InitializeObject))));
        Assert.Equal("? -1", Exits(Then(new CilBuilder().Load(0).Op(CilOperation.InitializeObject))));
        Assert.Equal("? -1", Exits(Then(new CilBuilder().Access(CilOperation.LoadField, Second).Op(CilOperation.Pop))));
        Assert.Equal("? -1", Exits(Then(new CilBuilder().Op(CilOperation.InitializeObject))));
    }

    [Fact]
    public void AStoreOfAnUnknownNumberOrThroughAnotherObjectIsUnknown()
    {
        Assert.Equal("? -1", Exits(new CilBuilder().StoreState(-1).This().Load(0).Access(CilOperation.StoreField, First).Return()));
        Assert.Equal("? -1", Exits(new CilBuilder().StoreState(-1).Load(0).Number(-2).Access(CilOperation.StoreField, First).Return()));
    }

    [Fact]
    public void TheStatesAddressRefuses() =>
        Assert.Equal("refused", Exits(new CilBuilder().This().Access(CilOperation.LoadFieldAddress, First).Op(CilOperation.InitializeObject).Return()));

    // Each way round a loop and through a branch adds its number.
    [Fact]
    public void EveryPathCounts() => Assert.Equal("? 1 2", Exits(new CilBuilder().Label("again").Call(Seen).LoadState().Branch(CilOperation.BranchIfTrue, "two")
        .StoreState(1).Branch(CilOperation.Branch, "again").Label("two").StoreState(2).Return()));

    // state = -1; try { throw null; } finally { state = -2; }
    [Theory]
    [InlineData(CilExceptionRegionKind.Finally)]
    [InlineData(CilExceptionRegionKind.Fault)]
    public void AnExceptionLeavesWhatTheFinallyStores(CilExceptionRegionKind kind) => Assert.Equal("-2", Exits(
        new CilBuilder().StoreState(-1).Op(CilOperation.LoadNull).Op(CilOperation.Throw).StoreState(-2).Op(CilOperation.EndFinally), Region(kind, 3, 2, 5, 4)));

    // state = -1; try { Seen(); } finally { state = -2; }, where a leave counts with the finally and without.
    [Fact]
    public void ALeaveCountsBothWays() => Assert.Equal("-2 -1", Exits(new CilBuilder().StoreState(-1).Call(Seen).Branch(CilOperation.Leave, "end")
        .StoreState(-2).Op(CilOperation.EndFinally).Label("end").Return(), Region(CilExceptionRegionKind.Finally, 3, 2, 5, 4)));

    // A catch may let the exception pass, to the finally around it.
    [Fact]
    public void ACatchMayLetTheExceptionPass()
    {
        static CilBuilder Code() => new CilBuilder().StoreState(-1).Op(CilOperation.LoadNull).Op(CilOperation.Throw).Op(CilOperation.Pop).StoreState(5)
            .Branch(CilOperation.Leave, "end");
        var caught = Region(CilExceptionRegionKind.Catch, 3, 2, 5, 5);
        Assert.Equal("-1 5", Exits(Code().Label("end").Return(), caught));
        Assert.Equal("3 5", Exits(Code().StoreState(3).Op(CilOperation.EndFinally).Label("end").Return(), caught,
            Region(CilExceptionRegionKind.Finally, 3, 7, 10, 4)));
    }

    // A filter runs before the handlers inside it do.
    [Fact]
    public void AFilterRefuses() => Assert.Equal("refused", Exits(new CilBuilder().StoreState(-1).Call(Seen).Branch(CilOperation.Leave, "end")
        .Op(CilOperation.Pop).Number(1).Op(CilOperation.EndFilter).Op(CilOperation.Pop).Branch(CilOperation.Leave, "end").Label("end").Return(),
        new CilExceptionRegion(CilExceptionRegionKind.Filter, 3, 2, 8, 2, null, 5)));

    [Fact]
    public void AMethodTheObjectIsPassedToIsFollowed()
    {
        var code = Body(new CilBuilder().StoreState(-3).This().Call(Finally).StoreState(-2).Return());

        Assert.Equal("-2 -1", Exits(code, (Finally, Body(new CilBuilder().StoreState(-1).Call(Seen).Return()))));
        // It throws before it stores its own.
        Assert.Equal("-3 -2 -1", Exits(code, (Finally, Body(new CilBuilder().Call(Seen).StoreState(-1).Call(Seen).Return()))));
        // Its number is there after the call.
        Assert.Equal("7", Exits(Body(new CilBuilder().This().Call(Finally).Return()), (Finally, Body(new CilBuilder().StoreState(7).Return()))));
        // Called twice, it is read with each number.
        Assert.Equal("-1", Exits(Body(new CilBuilder().This().Call(Finally).This().Call(Finally).Return()),
            (Finally, Body(new CilBuilder().StoreState(-1).Call(Seen).Return()))));
    }

    [Fact]
    public void AMethodThatCannotBeFollowedRefuses()
    {
        var code = Body(new CilBuilder().StoreState(-1).This().Call(Finally).Return());
        Assert.Equal("refused", Exits(code));
        // One that calls itself.
        Assert.Equal("refused", Exits(code, (Finally, Body(new CilBuilder().This().Call(Finally).Return()))));
        Assert.Equal("refused", Exits(code, (Finally, Body(new CilBuilder().This().Access(CilOperation.LoadFieldAddress, First).Op(CilOperation.Pop).Return()))));
        // The object as another argument than the first, or taken by a constructor.
        Assert.Equal("refused", Exits(Body(new CilBuilder().Number(1).This().Call(Next).Return()), (Next, Body(new CilBuilder().Return()))));
        Assert.Equal("refused", Exits(Body(new CilBuilder().This().Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(3, Pair))).Op(CilOperation.Pop)
            .Return())));
    }

    [Fact]
    public void AnObjectThatGoesElsewhereRefuses() => Assert.Equal("refused", Exits(new CilBuilder().StoreState(-1).This().Local(CilOperation.StoreLocal, 0).Return()));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var bodies = new NamedBodies();
        var (uses, fields, graphs, quiet) = (new PassedUses(bodies), new InstanceFieldReader(), new ControlFlowGraphBuilderFactory().Create(), new NonThrowingInstructionClassifier());
        Assert.Throws<ArgumentNullException>(() => new CleanupExitReader(null!, uses, fields, graphs, quiet));
        Assert.Throws<ArgumentNullException>(() => new CleanupExitReader(bodies, null!, fields, graphs, quiet));
        Assert.Throws<ArgumentNullException>(() => new CleanupExitReader(bodies, uses, null!, graphs, quiet));
        Assert.Throws<ArgumentNullException>(() => new CleanupExitReader(bodies, uses, fields, null!, quiet));
        Assert.Throws<ArgumentNullException>(() => new CleanupExitReader(bodies, uses, fields, graphs, null!));
        Assert.Throws<ArgumentNullException>(() => Reader(bodies).Read(null!, Pair, First.Definition.Key));
        Assert.Throws<ArgumentNullException>(() => Reader(bodies).Read(Dispose, null!, First.Definition.Key));
    }

    // The object is passed by a load right before the call, Next taking it second; a load that is stored in a local is unknown.
    private sealed class PassedUses(NamedBodies bodies) : IObjectArgumentUseReader
    {
        public ImmutableArray<ObjectArgumentUse> Read(MethodInstanceModel method, int argument, CliTypeIdentity exactType)
        {
            if (bodies.Read(method, argument, exactType) is not { } body) return default;
            var uses = ImmutableArray.CreateBuilder<ObjectArgumentUse>();
            for (var index = 1; index < body.Instructions.Length; index++)
            {
                if (body.Instructions[index - 1].Operation != CilOperation.LoadArgument) continue;
                var taker = body.Instructions[index];
                if (taker.Operation == CilOperation.StoreLocal) return default;
                uses.Add(taker is { Operation: CilOperation.Call or CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var called } }
                    ? new(ObjectArgumentUseKind.Passed, index - 1,
                        new(index, called, called == Next ? 1 : 0) { Constructs = taker.Operation == CilOperation.NewObject })
                    : new(ObjectArgumentUseKind.Field, index - 1));
            }
            return uses.ToImmutable();
        }
    }
}
