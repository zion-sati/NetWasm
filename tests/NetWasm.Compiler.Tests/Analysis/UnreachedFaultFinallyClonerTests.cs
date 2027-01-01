// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class UnreachedFaultFinallyClonerTests
{
    private static readonly AssemblyIdentity Assembly = new("UnreachedFaultFinallyClonerTests");
    private static readonly IUnreachedHandlerFinder Unreached = new UnreachedHandlerFinder(new NonThrowingInstructionClassifier());

    // try { <operation> } fault { call }, as copying a finally leaves it, and a catch that nothing reaches, which is no copy's.
    [Theory]
    [InlineData(CilOperation.Nop, false)]
    [InlineData(CilOperation.Call, true)]
    public void OnlyAFaultThatAnExceptionReachesStays(CilOperation operation, bool stays)
    {
        var fault = Region(CilExceptionRegionKind.Fault, 0, 2, 2, 2);
        var other = Region(CilExceptionRegionKind.Catch, 4, 1, 5, 2);
        var copied = Body(
            [fault, other],
            I(0, operation),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(4)),
            I(2, CilOperation.Call),
            I(3, CilOperation.EndFinally),
            I(4, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(5, CilOperation.Pop),
            I(6, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(7, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(8, CilOperation.Return));

        var result = new UnreachedFaultFinallyCloner(new Copies(copied), Unreached, new ExceptionRegionRemover()).Rewrite(Body([]));

        Assert.Equal(stays ? [fault, other] : [other], result.ExceptionRegions);
        Assert.Equal(stays, ReferenceEquals(copied, result));
    }

    // A fault left in a body with no finally to copy is another pass's.
    [Fact]
    public void ABodyWithoutACopyStays()
    {
        var body = Body([Region(CilExceptionRegionKind.Fault, 0, 1, 1, 1)],
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(2)),
            I(1, CilOperation.EndFinally),
            I(2, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(3, CilOperation.Return));

        Assert.Same(body, new UnreachedFaultFinallyCloner(new Copies(body), Unreached, new ExceptionRegionRemover()).Rewrite(body));
    }

    [Fact]
    public void NeedsItsParts()
    {
        var copies = new Copies(Body([]));
        Assert.Throws<ArgumentNullException>("finallies", () => new UnreachedFaultFinallyCloner(null!, Unreached, new ExceptionRegionRemover()));
        Assert.Throws<ArgumentNullException>("unreached", () => new UnreachedFaultFinallyCloner(copies, null!, new ExceptionRegionRemover()));
        Assert.Throws<ArgumentNullException>("regions", () => new UnreachedFaultFinallyCloner(copies, Unreached, null!));
    }

    private sealed class Copies(CilMethodBody copied) : IFinallyCloner
    {
        public CilMethodBody Rewrite(CilMethodBody body) => copied;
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
