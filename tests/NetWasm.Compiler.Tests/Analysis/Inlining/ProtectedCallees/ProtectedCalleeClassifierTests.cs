// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ProtectedCallees;

// `0: nop; 1: leave 4; 2: pop; 3: leave 4; 4: ret` with the first two protected and the next two their handler.
public sealed class ProtectedCalleeClassifierTests
{
    private static readonly MethodInstanceModel Method = Instance("Callee", true);
    private readonly ProtectedCalleeClassifier _classifier = new();

    [Theory]
    [InlineData(CilExceptionRegionKind.Catch, true)]
    [InlineData(CilExceptionRegionKind.Finally, true)]
    [InlineData(CilExceptionRegionKind.Fault, true)]
    [InlineData(CilExceptionRegionKind.Filter, false)]
    public void OnlyAFilterKeepsTheMethodACall(CilExceptionRegionKind kind, bool supported) =>
        Assert.Equal(supported, _classifier.Supports(Method, Protected(Region(kind))));

    [Fact]
    public void ACaughtTypeIsClosed()
    {
        var region = Region(CilExceptionRegionKind.Catch);

        Assert.True(_classifier.Supports(Method, Protected(region with { CatchTypeIdentity = Point })));
        Assert.False(_classifier.Supports(Method, Protected(region with { CatchTypeIdentity = CliTypeIdentity.GenericParameter(true, 0) })));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AMethodWithAFrameOfItsOwnStaysACall(bool synchronized, bool runtimeAsync)
    {
        var definition = InliningShapes.Method("Callee", 0, true) with { IsSynchronized = synchronized, IsRuntimeAsync = runtimeAsync };

        Assert.False(_classifier.Supports(Instance(definition), Protected(Region(CilExceptionRegionKind.Finally))));
    }

    // A return in the protected block or in the handler would become a branch out of it.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void AReturnIsOutsideEveryRegion(int at, bool supported)
    {
        var body = Protected(Region(CilExceptionRegionKind.Catch));

        Assert.Equal(supported, _classifier.Supports(Method, body with
        {
            Instructions = body.Instructions.SetItem(at, I(at, CilOperation.Return)),
        }));
    }

    [Fact]
    public void AReturnBeforeTheProtectedBlockMoves()
    {
        var body = Protected(Region(CilExceptionRegionKind.Catch) with { TryOffset = 1, TryLength = 1 });

        Assert.True(_classifier.Supports(Method, body with { Instructions = body.Instructions.SetItem(0, I(0, CilOperation.Return)) }));
    }

    [Fact]
    public void WithNoneSupportedEveryOneStaysACall() =>
        Assert.False(NoProtectedCallees.Instance.Supports(Method, Protected(Region(CilExceptionRegionKind.Finally))));

    [Fact]
    public void ItNeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => _classifier.Supports(null!, Protected(Region(CilExceptionRegionKind.Catch))));
        Assert.Throws<ArgumentNullException>(() => _classifier.Supports(Method, null!));
    }

    private static CilExceptionRegion Region(CilExceptionRegionKind kind) => new(kind, 0, 2, 2, 2, null, null);

    private static CilMethodBody Protected(CilExceptionRegion region) => Body([],
    [
        I(0, CilOperation.Nop), I(1, CilOperation.Leave, Target(4)), I(2, CilOperation.Pop), I(3, CilOperation.Leave, Target(4)),
        I(4, CilOperation.Return),
    ]) with
    { ExceptionRegions = [region] };
}
