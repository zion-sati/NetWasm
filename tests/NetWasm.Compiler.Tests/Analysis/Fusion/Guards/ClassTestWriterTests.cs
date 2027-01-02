// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Guards;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Guards;

using static Constants.NonNullTestSupport;

public sealed class ClassTestWriterTests
{
    private static readonly MethodInstanceModel Declared = Method(2, isStatic: false, isVirtual: true);
    private static readonly MethodInstanceModel Own = Method(3, isStatic: false, isVirtual: true);

    // return receiver.Declared(), at line 40, after a jump to the call's receiver.
    private static CilMethodBody Calling()
    {
        var body = Body(Method(1, parameters: [Object]), [Arg(0), Branch(CilOperation.BranchIfFalse, 2), Arg(0),
            (CilOperation.CallVirtual, new CilOperand.MethodInstance(Declared)), Ret()], locals: [Int32]).Body;
        return body with { Instructions = body.Instructions.SetItem(3, body.Instructions[3] with { SequencePointOffset = 40 }) };
    }

    [Fact]
    public void TheClassIsTestedAndRunsItsOwnMethod()
    {
        var written = new ClassTestWriter().Write(Calling(), new(3, Owner, Own));

        var code = written.Instructions;
        Assert.Equal(
        [
            CilOperation.LoadArgument, CilOperation.BranchIfFalse, CilOperation.LoadArgument,
            CilOperation.StoreLocal, CilOperation.LoadLocal, CilOperation.GetObjectType, CilOperation.LoadTypeToken, CilOperation.MaterializeType,
            CilOperation.CompareEqual, CilOperation.BranchIfFalse,
            CilOperation.LoadLocal, CilOperation.Call, CilOperation.Branch,
            CilOperation.LoadLocal, CilOperation.CallVirtual, CilOperation.Nop, CilOperation.Return,
        ], code.Select(static instruction => instruction.Operation));
        Assert.Equal((new CilOperand.TypeIdentity(Owner), new CilOperand.MethodInstance(Own), new CilOperand.MethodInstance(Declared)),
            (code[6].Operand, code[11].Operand, code[14].Operand));
        Assert.Equal((code[2].Offset, code[13].Offset, code[15].Offset), (Target(code[1]), Target(code[9]), Target(code[12])));
        // The receiver has a local of its own, and every new instruction is the call's line.
        Assert.All([code[3], code[4], code[10], code[13]], static use => Assert.Equal(new CilOperand.Index(1), use.Operand));
        Assert.Equal([Int32, Owner], written.LocalSignatureTypes);
        Assert.Equal(Calling().MaxStack + 1, written.MaxStack);
        Assert.Equal([CliValueKind.I4, CliValueKind.ManagedReference], written.Locals);
        Assert.All(code[3..16], static instruction => Assert.Equal(40, instruction.LineOffset));
    }

    [Fact]
    public void EveryArgumentIsRequired() => Assert.Throws<ArgumentNullException>(() => new ClassTestWriter().Write(null!, default));

    private static int Target(CilInstruction branch) => ((CilOperand.BranchTarget)branch.Operand).Offset;
}
