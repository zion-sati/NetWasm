// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class StoredParameterLoadForwarderTests
{
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    // `p = null; if (p is null)` on an out parameter: the reload reads the constant just stored, and the store stays.
    [Fact]
    public void AConstantStoredThroughAParameterIsTheValueItsReloadReads()
    {
        var body = Rewrite(Stores(Object, Instruction(1, CilOperation.LoadNull)));

        Assert.Equal(CilOperation.StoreObject, body.Instructions[2].Operation);
        Assert.Equal((3, 4, CilOperation.LoadNull), (body.Instructions[3].Offset, body.Instructions[3].NextOffset,
            body.Instructions[3].Operation));
        Assert.Equal(CilOperation.Nop, body.Instructions[4].Operation);
    }

    [Fact]
    public void AnInt32ConstantForwardsToo()
    {
        var body = Rewrite(Stores(Int, Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(7))));

        Assert.Equal(new CilOperand.ConstantI4(7), body.Instructions[3].Operand);
        Assert.Equal(CilOperation.Nop, body.Instructions[4].Operation);
    }

    // The address was pushed before an argument check whose branch alone enters the store's block, around its throw
    // (as `ArgumentNullException.ThrowIfNull` inlined leaves it): the walk goes on past the branch. Something falling into
    // that block as well could bring another address, so then the reload stays.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAddressMayComeFromBeforeAGuardsBranch(bool fallsIn)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Instruction(3, fallsIn ? CilOperation.Nop : CilOperation.LoadNull),
            Instruction(4, fallsIn ? CilOperation.Nop : CilOperation.Throw),
            Instruction(5, CilOperation.LoadNull),
            Instruction(6, CilOperation.StoreObject, new CilOperand.TypeIdentity(Object)),
            Instruction(7, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(8, CilOperation.LoadObject, new CilOperand.TypeIdentity(Object)),
            Instruction(9, CilOperation.Return));

        var rewritten = Forwarder().Rewrite(body);

        if (fallsIn)
        {
            Assert.Same(body, rewritten);
            return;
        }
        Assert.Equal(CilOperation.LoadNull, rewritten.Instructions[7].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[8].Operation);
    }

    // Each case leaves the reload: the value is not a constant, the parameter changes or has its address taken (another
    // address, or a write through it), another path enters between the store and the reload, the reload is another
    // parameter or type, or the store's address does not come from the parameter.
    [Theory]
    [InlineData("local value")]
    [InlineData("starg")]
    [InlineData("ldarga")]
    [InlineData("entered")]
    [InlineData("other parameter")]
    [InlineData("other type")]
    [InlineData("address from a local")]
    public void LeavesTheReloadWhenItCannotProveTheValue(string shape)
    {
        var value = shape == "local value"
            ? Instruction(1, CilOperation.LoadLocal, new CilOperand.Index(0))
            : Instruction(1, CilOperation.LoadNull);
        var instructions = Stores(Object, value).Instructions.ToList();
        switch (shape)
        {
            case "starg" or "ldarga":
                instructions.AddRange(
                [
                    Instruction(9, shape == "starg" ? CilOperation.LoadNull : CilOperation.LoadArgumentAddress,
                        shape == "starg" ? null : new CilOperand.Index(1)),
                    Instruction(10, shape == "starg" ? CilOperation.StoreArgument : CilOperation.Pop,
                        shape == "starg" ? new CilOperand.Index(1) : null),
                ]);
                break;
            case "entered":
                instructions.Add(Instruction(9, CilOperation.Branch, new CilOperand.BranchTarget(3)));
                break;
            case "other parameter":
                instructions[3] = Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(0));
                break;
            case "other type":
                instructions[4] = Instruction(4, CilOperation.LoadObject, new CilOperand.TypeIdentity(Int));
                break;
            case "address from a local":
                instructions[0] = Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0));
                break;
        }
        var body = Body([.. instructions]);

        Assert.Same(body, Forwarder().Rewrite(body));
    }

    // ldarg.1; value; stobj T; ldarg.1; ldobj T; brfalse; ...; ret
    private static CilMethodBody Stores(CliTypeIdentity type, CilInstruction value) => Body(
        Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
        value,
        Instruction(2, CilOperation.StoreObject, new CilOperand.TypeIdentity(type)),
        Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(1)),
        Instruction(4, CilOperation.LoadObject, new CilOperand.TypeIdentity(type)),
        Instruction(5, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
        Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        Instruction(7, CilOperation.Return),
        Instruction(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        Instruction(9, CilOperation.Return));

    private static CilMethodBody Rewrite(CilMethodBody body)
    {
        var rewritten = Forwarder().Rewrite(body);
        Assert.NotSame(body, rewritten);
        return rewritten;
    }

    private static StoredParameterLoadForwarder Forwarder() => new(new StackEffectResolver(OperandCalledMethodResolver.Instance));
}
