// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.FormatCalls;

public sealed class FormatForwardReaderTests
{
    private static readonly MethodInstanceModel Format = FormatMethods.Method("Format", FormatMethods.Text);
    private static readonly CompositeFormatCall One = new(1, Provider: false);
    private static readonly CompositeFormatCall Array = new(0, Provider: false, Params: true);

    [Fact]
    public void ReadsTheMethodTheParametersArePassedTo()
    {
        Assert.Same(Format, Read(One, FormatMethods.Load(0), FormatMethods.Load(1), FormatMethods.Call(Format), FormatMethods.Return));
        Assert.Same(Format, Read(Array, FormatMethods.Load(0), FormatMethods.Load(1), FormatMethods.Call(Format), FormatMethods.Return));
        Assert.Same(Format, Read(new(1, Provider: true), FormatMethods.Load(0), FormatMethods.Load(1), FormatMethods.Load(2),
            FormatMethods.Call(Format), FormatMethods.Return));
    }

    [Fact]
    public void ABodyThatDoesAnythingElseIsNone()
    {
        Assert.Null(Read(One, FormatMethods.Load(0), FormatMethods.Call(Format), FormatMethods.Return));
        Assert.Null(Read(One, FormatMethods.Load(1), FormatMethods.Load(0), FormatMethods.Call(Format), FormatMethods.Return));
        Assert.Null(Read(One, FormatMethods.Load(0), (CilOperation.LoadNull, null), FormatMethods.Call(Format), FormatMethods.Return));
        Assert.Null(Read(One, FormatMethods.Load(0), FormatMethods.Load(1), (CilOperation.CallVirtual, new CilOperand.MethodInstance(Format)), FormatMethods.Return));
        Assert.Null(Read(One, FormatMethods.Load(0), FormatMethods.Load(1), FormatMethods.Call(Format), (CilOperation.Throw, null)));
        Assert.Null(Read(One, FormatMethods.Load(0), FormatMethods.Load(1), (CilOperation.Call, null), FormatMethods.Return));
    }

    // args is null ? format : string.Format(format, args)
    [Fact]
    public void AParamsForwarderMayFirstReturnTheFormatForANullArray()
    {
        Assert.Same(Format, Read(Array, Guarded()));
        Assert.Null(Read(new(4, Provider: false), Guarded()));
        (int Index, (CilOperation, CilOperand?) Instruction)[] changes =
        [
            (0, FormatMethods.Load(0)),
            (1, (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6))),
            (1, (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7))),
            (6, FormatMethods.Load(1)),
            (7, (CilOperation.Throw, null)),
        ];
        foreach (var (index, instruction) in changes)
        {
            var changed = Guarded();
            changed[index] = instruction;
            Assert.Null(Read(Array, changed));
        }
    }

    [Fact]
    public void RejectsAMissingBody() =>
        Assert.Throws<ArgumentNullException>(() => new FormatForwardReader(new OperandMethods()).Read(null!, One));

    private static (CilOperation, CilOperand?)[] Guarded() =>
    [
        FormatMethods.Load(1), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)),
        FormatMethods.Load(0), FormatMethods.Load(1), FormatMethods.Call(Format), FormatMethods.Return,
        FormatMethods.Load(0), FormatMethods.Return,
    ];

    private static MethodInstanceModel? Read(CompositeFormatCall shape, params (CilOperation, CilOperand?)[] code) =>
        new FormatForwardReader(new OperandMethods()).Read(FormatMethods.Body(code), shape);
}
