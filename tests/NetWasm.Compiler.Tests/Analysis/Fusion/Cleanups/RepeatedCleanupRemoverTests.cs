// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static CleanupFixtures;
using static ObjectReplacementFixtures;

public sealed class RepeatedCleanupRemoverTests
{
    private readonly Parts _parts = new();

    private CilMethodBody Remove(CilMethodBody body, params CleanupCall[] calls) =>
        new RepeatedCleanupRemover(_parts, _parts, new ExceptionRegionRemover()).Remove(body, [.. calls]);

    // MoveNext's code at 2 to 5 with its handler at 6 to 8, inside the foreach's try, 2 to 9, whose finally follows.
    private static CilBuilder Code(Func<CilBuilder, CilBuilder>? inner = null, Func<CilBuilder, CilBuilder>? outer = null) => (outer ?? Tested)(
        (inner ?? (static code => code.Load(1).Call(Dispose)))(new CilBuilder().New(1)
            .Load(1).Access(CilOperation.LoadField, First).Op(CilOperation.Pop).Branch(CilOperation.Leave, "next"))
        .Op(CilOperation.EndFinally).Label("next").Branch(CilOperation.Leave, "end"))
        .Op(CilOperation.EndFinally).Label("end").Return();

    private static CilBuilder Tested(CilBuilder code) => code.Load(1).Branch(CilOperation.BranchIfFalse, "none").Load(1).Call(Dispose).Label("none");

    private static CilMethodBody Loop(CilBuilder code, CilExceptionRegionKind inner = CilExceptionRegionKind.Fault,
        CilExceptionRegionKind outer = CilExceptionRegionKind.Finally, params CilExceptionRegion[] others)
    {
        var body = Body(code);
        return body with
        {
            ExceptionRegions = [Region(inner, 2, 4, 6, 3), .. others, Region(outer, 2, 8, 10, body.Instructions.Length - 11)],
        };
    }

    private static CleanupCall Waiting(CilMethodBody body, int local = 1, MethodInstanceModel? method = null) =>
        new(body.Instructions.Length - 3, local, method ?? Dispose);

    private bool Removes(CilMethodBody body)
    {
        var removed = Remove(body, Waiting(body));
        if (ReferenceEquals(removed, body)) return false;
        Assert.Equal(body.ExceptionRegions.Where(static region => region.Kind != CilExceptionRegionKind.Fault), removed.ExceptionRegions);
        return true;
    }

    [Fact]
    public void AHandlerThatDoesWhatTheFinallyAroundItDoesIsRemoved()
    {
        var body = Loop(Code());

        var removed = Remove(body, Waiting(body));

        Assert.Equal([body.ExceptionRegions[1]], removed.ExceptionRegions);
        Assert.Equal(CilOperation.Branch, removed.Instructions[5].Operation);
        Assert.All(removed.Instructions[6..9], static instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        Assert.Equal((Dispose, Pair), _parts.Asked);
        Assert.Same(body.ExceptionRegions[1], _parts.Region);
    }

    [Fact]
    public void TheFinallyNeedNotTestForNull()
    {
        Assert.True(Removes(Loop(Code(outer: static code => code.Load(1).Call(Dispose)))));
        Assert.True(Removes(Loop(Code(outer: static code => code.Load(1).Call(Dispose, CilOperation.CallVirtual).Number(1).Op(CilOperation.Pop)))));
    }

    [Fact]
    public void AFinallyThatStartsWithAnythingElseKeepsTheHandler()
    {
        Assert.False(Removes(Loop(Code(outer: static code => code.Load(0).Call(Dispose)))));
        Assert.False(Removes(Loop(Code(outer: static code => code.Load(1).Call(Finally)))));
        Assert.False(Removes(Loop(Code(outer: static code => code.Load(1).Op(CilOperation.Pop)))));
        Assert.False(Removes(Loop(Code(outer: static code => code.Number(1).Op(CilOperation.Pop).Load(1).Call(Dispose)))));
        Assert.False(Removes(Loop(Code(outer: static code => code.Load(0).Branch(CilOperation.BranchIfFalse, "none").Load(1).Call(Dispose).Label("none")))));
        Assert.False(Removes(Loop(Code(outer: static code => code))));
    }

    // A cleanup that throws leaves something else in the object with one than with two.
    [Fact]
    public void AFinallyThatReadsTheObjectAfterwardsKeepsTheHandler() =>
        Assert.False(Removes(Loop(Code(outer: static code => Tested(code).Load(1).Op(CilOperation.Pop)))));

    [Fact]
    public void AHandlerThatDoesAnythingElseStays()
    {
        static CilMethodBody With(Func<CilBuilder, CilBuilder> inner)
        {
            var body = Loop(Code(inner));
            var length = body.Instructions.TakeWhile(static instruction => instruction.Operation != CilOperation.EndFinally).Count() - 5;
            return body with
            {
                ExceptionRegions = [Region(CilExceptionRegionKind.Fault, 2, 4, 6, length),
                    Region(CilExceptionRegionKind.Finally, 2, 5 + length, 7 + length, body.Instructions.Length - 8 - length)],
            };
        }
        Assert.True(Removes(With(static code => code.Load(1).Op(CilOperation.Nop).Call(Dispose))));
        Assert.False(Removes(With(static code => code.Load(0).Call(Dispose))));
        Assert.False(Removes(With(static code => code.Load(1).Call(Finally))));
        Assert.False(Removes(With(static code => code.Local(CilOperation.LoadLocalAddress, 1).Call(Dispose))));
        Assert.False(Removes(With(static code => code.Load(1).Op(CilOperation.Pop))));
        Assert.False(Removes(With(static code => code.Load(1).Call(Dispose).Number(1).Op(CilOperation.Pop))));
    }

    // A catch keeps the exception, and a finally runs without one.
    [Theory]
    [InlineData(CilExceptionRegionKind.Catch, CilExceptionRegionKind.Finally)]
    [InlineData(CilExceptionRegionKind.Finally, CilExceptionRegionKind.Finally)]
    [InlineData(CilExceptionRegionKind.Fault, CilExceptionRegionKind.Catch)]
    [InlineData(CilExceptionRegionKind.Fault, CilExceptionRegionKind.Fault)]
    public void OnlyAFaultHandlerInAFinallysTryIsRemoved(CilExceptionRegionKind inner, CilExceptionRegionKind outer)
    {
        var body = Loop(Code(), inner, outer);

        Assert.Same(body, Remove(body, Waiting(body)));
    }

    // Another handler runs between the two.
    [Fact]
    public void AHandlerWithAnotherRegionAroundItStays() =>
        Assert.False(Removes(Loop(Code(), others: Region(CilExceptionRegionKind.Catch, 2, 7, 9, 1))));

    [Fact]
    public void AHandlerWithNoRegionAroundItStays()
    {
        var body = Loop(Code());
        body = body with { ExceptionRegions = [body.ExceptionRegions[0], Region(CilExceptionRegionKind.Finally, 3, 7, 10, 5)] };
        Assert.False(Removes(body));
        body = body with { ExceptionRegions = [body.ExceptionRegions[0], Region(CilExceptionRegionKind.Finally, 2, 3, 10, 5)] };
        Assert.False(Removes(body));
    }

    // Its nops would run off the method's end.
    [Fact]
    public void AHandlerAtTheMethodsEndStays()
    {
        var body = Body(new CilBuilder().New(1).Load(1).Op(CilOperation.Pop).Branch(CilOperation.Leave, "end").Load(1).Call(Dispose).Op(CilOperation.EndFinally)
            .Label("end").Return().Load(1).Call(Dispose).Op(CilOperation.EndFinally),
            Region(CilExceptionRegionKind.Fault, 2, 2, 9, 3), Region(CilExceptionRegionKind.Finally, 2, 3, 5, 3));

        Assert.Same(body, Remove(body, new CleanupCall(6, 1, Dispose)));
    }

    [Fact]
    public void ACleanupThatDidNotWaitOrOfAnUnknownObjectStays()
    {
        var body = Loop(Code());
        Assert.Same(body, Remove(body));
        Assert.Same(body, Remove(body, Waiting(body, local: 0)));
        Assert.Same(body, Remove(body, Waiting(body, method: Finally)));
        _parts.Type = null;
        Assert.Same(body, Remove(body, Waiting(body)));
    }

    // Two cleanups can wait for one object, in the handlers of two loops over it.
    [Fact]
    public void OneOfTheWaitingCleanupsIsEnough()
    {
        var body = Loop(Code());

        Assert.Single(Remove(body, Waiting(body, local: 0), Waiting(body), Waiting(body) with { Offset = 1 }).ExceptionRegions);
    }

    [Fact]
    public void ACleanupThatMayNotRunAgainStays()
    {
        _parts.IsAgain = false;
        Assert.False(Removes(Loop(Code())));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var regions = new ExceptionRegionRemover();
        Assert.Throws<ArgumentNullException>(() => new RepeatedCleanupRemover(null!, _parts, regions));
        Assert.Throws<ArgumentNullException>(() => new RepeatedCleanupRemover(_parts, null!, regions));
        Assert.Throws<ArgumentNullException>(() => new RepeatedCleanupRemover(_parts, _parts, null!));
        Assert.Throws<ArgumentNullException>(() => Remove(null!));
    }

    private sealed class Parts : ICleanedObjectReader, IRepeatableCleanupDecider
    {
        public CliTypeIdentity? Type { get; set; } = Pair;

        public bool IsAgain { get; set; } = true;

        public (MethodInstanceModel, CliTypeIdentity)? Asked { get; private set; }

        public CilExceptionRegion? Region { get; private set; }

        public CliTypeIdentity? Read(CilMethodBody body, int local, CilExceptionRegion region)
        {
            Region = region;
            return local == 1 ? Type : null;
        }

        public bool IsRepeatable(MethodInstanceModel method, CliTypeIdentity type)
        {
            Asked = (method, type);
            return IsAgain;
        }
    }
}
