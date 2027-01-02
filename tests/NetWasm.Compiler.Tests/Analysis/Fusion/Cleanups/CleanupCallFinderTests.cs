// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static CleanupFixtures;
using static ObjectReplacementFixtures;

public sealed class CleanupCallFinderTests
{
    private static readonly CilMethodBody Plain = Body(new CilBuilder().Return());
    private static readonly CilMethodBody Faulting = Body(
        new CilBuilder().Branch(CilOperation.Leave, "end").Op(CilOperation.EndFinally).Label("end").Return(), Region(CilExceptionRegionKind.Fault, 0, 1, 1, 1));

    private static string Find(CilMethodBody body, int[] planned, params (MethodInstanceModel, CilMethodBody)[] bodies) =>
        string.Join(" ", new CleanupCallFinder(new NamedBodies(bodies)).Find(new(body, [.. planned]))
            .Select(static call => $"{call.Offset}:{call.Local}:{call.Method.Definition.Name}"));

    // foreach (...) over the iterator in local 1: MoveNext at 3, Dispose at 6.
    private static CilBuilder Loop() => new CilBuilder().New(1)
        .Load(1).Call(Next).Branch(CilOperation.Leave, "end")
        .Load(1).Call(Dispose).Op(CilOperation.EndFinally)
        .Label("end").Load(1).Call(Dispose).Return();

    private static CilMethodBody Looped(CilExceptionRegionKind kind = CilExceptionRegionKind.Finally) => Body(Loop(), Region(kind, 2, 3, 5, 3));

    [Fact]
    public void ACleanupOfAnObjectWhoseGuardedCallHasAFaultHandlerIsFound() =>
        Assert.Equal("6:1:Dispose", Find(Looped(), [3, 6, 9], (Next, Faulting), (Dispose, Plain)));

    [Theory]
    [InlineData(CilExceptionRegionKind.Fault)]
    [InlineData(CilExceptionRegionKind.Catch)]
    public void OnlyAFinallyCleansUp(CilExceptionRegionKind kind) => Assert.Equal("", Find(Looped(kind), [3, 6, 9], (Next, Faulting)));

    [Fact]
    public void ACleanupWithNothingToRepeatIsNotFound()
    {
        Assert.Equal("", Find(Looped(), [3, 6], (Next, Plain)));
        Assert.Equal("", Find(Looped(), [3, 6]));
        // Either call is not planned.
        Assert.Equal("", Find(Looped(), [6], (Next, Faulting)));
        Assert.Equal("", Find(Looped(), [3], (Next, Faulting)));
        // Only a method called after the region has the handler.
        Assert.Equal("", Find(Looped(), [6, 9], (Dispose, Faulting)));
    }

    [Fact]
    public void ACleanupOfAnotherValueThanALocalIsNotFound()
    {
        var body = Body(new CilBuilder().This().Call(Next).Branch(CilOperation.Leave, "end").This().Op(CilOperation.Nop).Call(Dispose)
            .Op(CilOperation.EndFinally).Label("end").Return(), Region(CilExceptionRegionKind.Finally, 0, 3, 3, 4));

        Assert.Equal("", Find(body, [1, 5], (Next, Faulting)));
    }

    [Fact]
    public void WithoutAFinallyNoBodyIsRead() =>
        Assert.Equal("", Find(Body(Loop(), []), [3, 6, 9], (Next, Faulting)));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new CleanupCallFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new CleanupCallFinder(new NamedBodies()).Find(null!));
    }
}
