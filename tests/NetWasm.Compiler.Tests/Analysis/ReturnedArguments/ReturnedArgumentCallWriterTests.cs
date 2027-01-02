// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

public sealed class ReturnedArgumentCallWriterTests
{
    [Fact]
    public void TheOnlyValueIsStoredFromTheStack()
    {
        var callee = Method(1, ReturnedArgumentsKit.Void, Number, Ref(Text));
        var members = new TwoValues();

        var (code, local) = new ReturnedArgumentCallWriter(members).Write(CilOperation.CallVirtual, new(3, callee, [new(1, 2, (true, 4), Text)]), 7);

        Assert.Null(local);
        Assert.Empty(members.Asked);
        Assert.Equal(["CallVirtual M1[returns 1]", "StoreArgument 4"], Lines(code));
        var copy = ((CilOperand.MethodInstance)code[0].Operand).Value;
        Assert.Equal(Text, copy.Signature.ReturnSignatureType);
        Assert.Equal([Number, Text], copy.Signature.ParameterSignatureTypes);
        Assert.Equal([Text], copy.ReturnedArguments!.Values);
        Assert.Same(callee.Signature, copy.ReturnedArguments.Signature);
    }

    [Fact]
    public void SeveralValuesAreReadFromTheirStruct()
    {
        var callee = Method(2, isStatic: false, Wide, Ref(Number));
        var members = new TwoValues();

        var (code, local) = new ReturnedArgumentCallWriter(members).Write(CilOperation.Call, new(3, callee, [new(1, 2, (false, 4), Number)]), 7);

        Assert.Equal(TwoValues.Type, local);
        Assert.Equal([Wide, Number], members.Asked);
        Assert.Equal(["Call M2[returns 1]", "StoreLocal 7", "LoadLocalAddress 7", "LoadField Item2", "StoreLocal 4", "LoadLocalAddress 7", "LoadField Item1"], Lines(code));
        var copy = ((CilOperand.MethodInstance)code[0].Operand).Value;
        Assert.Equal(TwoValues.Type, copy.Signature.ReturnSignatureType);
        Assert.Equal([Number], copy.Signature.ParameterSignatureTypes);
    }

    [Fact]
    public void AMethodWithoutAResultLeavesNone()
    {
        var callee = Method(3, ReturnedArgumentsKit.Void, Ref(Number), Ref(Text));

        var (code, _) = new ReturnedArgumentCallWriter(new TwoValues()).Write(CilOperation.Call,
            new(3, callee, [new(0, 1, (false, 0), Number), new(1, 2, (false, 1), Text)]), 2);

        Assert.Equal(["Call M3[returns 0,1]", "StoreLocal 2", "LoadLocalAddress 2", "LoadField Item1", "StoreLocal 0", "LoadLocalAddress 2", "LoadField Item2",
            "StoreLocal 1"], Lines(code));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallWriter(new TwoValues()).Write(CilOperation.Call, null!, 0));
    }
}
