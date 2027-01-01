// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class UnreachedHandlerFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("UnreachedHandlerFinderTests");

    // try { try { <operation> } fault { call } } fault { call }: the inner handler's call is no way into the outer one once nothing
    // runs that handler. A nop reaches neither, a call both.
    [Theory]
    [InlineData(CilOperation.Nop, 2)]
    [InlineData(CilOperation.Call, 0)]
    public void AHandlerInsideTheProtectedBlockCountsOnlyIfItRuns(CilOperation operation, int found)
    {
        var inner = Region(CilExceptionRegionKind.Fault, 0, 2, 2, 2);
        var outer = Region(CilExceptionRegionKind.Fault, 0, 5, 5, 2);
        var body = Body(
            [inner, outer],
            I(0, operation),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(4)),
            I(2, CilOperation.Call),
            I(3, CilOperation.EndFinally),
            I(4, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(5, CilOperation.Call),
            I(6, CilOperation.EndFinally),
            I(7, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(8, CilOperation.Return));

        Assert.Equal(found, new UnreachedHandlerFinder(new NonThrowingInstructionClassifier()).Find(body).Length);
    }

    // The inner finally runs whatever happens, so what it does counts for the handler around it. A filter is code of its own.
    [Theory]
    [InlineData(CilExceptionRegionKind.Finally, CilExceptionRegionKind.Fault)]
    [InlineData(CilExceptionRegionKind.Fault, CilExceptionRegionKind.Filter)]
    [InlineData(CilExceptionRegionKind.Fault, CilExceptionRegionKind.Finally)]
    public void AFinallyAndAFilterStay(CilExceptionRegionKind innerKind, CilExceptionRegionKind outerKind)
    {
        var inner = Region(innerKind, 1, 1, 2, 1);
        var outer = Region(outerKind, 0, 4, 4, 1);
        var body = Body(
            [inner, outer],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(3)),
            I(2, CilOperation.EndFinally),
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            I(4, CilOperation.EndFinally),
            I(5, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(6, CilOperation.Return));

        Assert.DoesNotContain(outer, new UnreachedHandlerFinder(new NonThrowingInstructionClassifier()).Find(body));
    }

    [Fact]
    public void NeedsItsParts()
    {
        Assert.Throws<ArgumentNullException>("quiet", () => new UnreachedHandlerFinder(null!));
        Assert.Throws<ArgumentNullException>("body", () => new UnreachedHandlerFinder(new NonThrowingInstructionClassifier()).Find(null!));
    }

    private static CilExceptionRegion Region(CilExceptionRegionKind kind, int tryOffset, int tryLength, int handlerOffset, int handlerLength) =>
        new(kind, tryOffset, tryLength, handlerOffset, handlerLength, null, null);

    private static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    private static CilMethodBody Body(CilExceptionRegion[] regions, params CilInstruction[] instructions) =>
        new(new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true,
                MethodSignatureModel.Create(CliValueKind.I4), 0),
            2, [CliValueKind.I4], [.. instructions])
        {
            ExceptionRegions = [.. regions],
        };
}
