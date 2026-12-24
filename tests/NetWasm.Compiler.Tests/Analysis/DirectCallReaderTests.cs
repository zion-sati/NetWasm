// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.DeadValues;

namespace NetWasm.Compiler.Tests.Analysis;

// A call that names its method and does not suspend; never a callvirt or a function pointer load.
public sealed class DirectCallReaderTests
{
    private static readonly MethodInstanceModel Callee = EffectFreeTestSupport.Method(1);

    [Fact]
    public void CallNamesItsMethod() =>
        Assert.Same(Callee, new DirectCallReader().Read(Instruction(CilOperation.Call, new CilOperand.MethodInstance(Callee))));

    [Theory]
    [InlineData(CilOperation.CallVirtual, false, true)]
    [InlineData(CilOperation.LoadFunction, false, true)]
    [InlineData(CilOperation.Call, true, true)]
    [InlineData(CilOperation.Call, false, false)]
    public void OtherInstructionsAreNoDirectCall(CilOperation operation, bool suspends, bool namesMethod)
    {
        var operand = namesMethod ? new CilOperand.MethodInstance(Callee) : (CilOperand)new CilOperand.None();

        Assert.Null(new DirectCallReader().Read(Instruction(operation, operand) with { Suspends = suspends }));
    }

    [Fact]
    public void NullInstructionThrows() => Assert.Throws<ArgumentNullException>(() => new DirectCallReader().Read(null!));

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
