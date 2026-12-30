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
    private readonly PlannedCallWriter _writer = new(new Expander());

    private static CilMethodBody Calls() => Body(new CilBuilder()
        .Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(Next))
        .Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(Next)).Return());

    [Fact]
    public void ACallOnTheObjectBecomesADirectCallToTheMethodItReaches()
    {
        var body = Calls();

        var (written, offsets) = _writer.Write(body, [new(1, Override, 0)]);

        Assert.Equal(body.Instructions[0], written.Instructions[0]);
        Assert.Equal(CilOperation.Call, written.Instructions[1].Operation);
        Assert.Equal(new CilOperand.MethodInstance(Override), written.Instructions[1].Operand);
        Assert.Equal(body.Instructions[1].Offset, written.Instructions[1].Offset);
        Assert.Equal([body.Instructions[1].Offset], offsets);
    }

    // Its receiver may be null.
    [Fact]
    public void ACallThatOnlyTakesTheObjectKeepsItsNullCheck() =>
        Assert.Equal(CilOperation.CallVirtual, _writer.Write(Calls(), [new(0, Next, 1) { ChecksReceiver = true }]).Body.Instructions[0].Operation);

    // Every planned call is found again in the new numbering, a construction's at its constructor call.
    [Fact]
    public void AConstructionIsExpandedInPlace()
    {
        var constructor = Constructor(3, Pair);
        var body = Body(new CilBuilder()
            .Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(Next))
            .Op(CilOperation.NewObject, new CilOperand.MethodInstance(constructor))
            .Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(Next)).Return());

        var (written, offsets) = _writer.Write(body, [new(0, Override, 0), new(1, constructor, 1) { Constructs = true }, new(2, Override, 0)]);

        Assert.Equal([CilOperation.Call, CilOperation.Nop, CilOperation.Call, CilOperation.LoadLocal, CilOperation.Call, CilOperation.Return],
            written.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal([0, 2, 4], offsets.Order());
        Assert.Equal([new CilOperand.MethodInstance(Override), new CilOperand.MethodInstance(constructor), new CilOperand.MethodInstance(Override)],
            offsets.Order().Select(offset => written.Instructions.Single(instruction => instruction.Offset == offset).Operand));
        Assert.Equal([.. body.LocalSignatureTypes, Pair], written.LocalSignatureTypes);
        Assert.Equal(body.MaxStack + 1, written.MaxStack);
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>(() => _writer.Write(null!, []));

    // A nop for the creation, the constructor's call and a load of the object.
    private sealed class Expander : IConstructionExpander
    {
        public ExpandedConstruction Expand(CilInstruction construction, MethodInstanceModel constructor, int firstLocal) => new(
        [
            new(0, 1, CilOperation.Nop, new CilOperand.None()),
            construction with { Operation = CilOperation.Call },
            new(0, 1, CilOperation.LoadLocal, new CilOperand.Index(firstLocal)),
        ], 1, [constructor.DeclaringType]);
    }
}
