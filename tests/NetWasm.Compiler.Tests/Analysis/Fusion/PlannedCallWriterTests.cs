// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class PlannedCallWriterTests
{
    private static readonly MethodInstanceModel Next = Method(1, "Next", isStatic: false, Pair, Pair);
    private static readonly MethodInstanceModel Override = Method(2, "Override", isStatic: false, Pair, Pair);
    private readonly PlannedCallWriter _writer = new();

    private static CilMethodBody Calls() => Body(new CilBuilder()
        .Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(Next))
        .Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(Next)).Return());

    [Fact]
    public void ACallOnTheObjectBecomesADirectCallToTheMethodItReaches()
    {
        var body = Calls();

        var written = _writer.Write(body, [new(1, Override, 0)]);

        Assert.Equal(body.Instructions[0], written.Instructions[0]);
        Assert.Equal(CilOperation.Call, written.Instructions[1].Operation);
        Assert.Equal(new CilOperand.MethodInstance(Override), written.Instructions[1].Operand);
        Assert.Equal(body.Instructions[1].Offset, written.Instructions[1].Offset);
    }

    // Its receiver may be null.
    [Fact]
    public void ACallThatOnlyTakesTheObjectKeepsItsNullCheck() =>
        Assert.Equal(CilOperation.CallVirtual, _writer.Write(Calls(), [new(0, Next, 1) { ChecksReceiver = true }]).Instructions[0].Operation);

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>(() => _writer.Write(null!, []));
}
