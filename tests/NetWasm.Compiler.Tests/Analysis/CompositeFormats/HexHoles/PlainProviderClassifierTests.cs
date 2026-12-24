// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

public sealed class PlainProviderClassifierTests
{
    private static readonly CliTypeIdentity Culture = HandlerCode.Type("System.Globalization", "CultureInfo");

    [Fact]
    public void NullAndTheInvariantCultureArePlain()
    {
        Assert.True(IsPlain(CilOperation.LoadNull, new CilOperand.None()));
        Assert.True(IsPlain(HandlerCode.Method("get_InvariantCulture", Culture)));
    }

    [Fact]
    public void AnyOtherProviderIsNot()
    {
        Assert.False(IsPlain(HandlerCode.Method("get_CurrentCulture", Culture)));
        Assert.False(IsPlain(HandlerCode.Method("get_InvariantCulture", HandlerCode.Builder)));
        Assert.False(IsPlain(CilOperation.Call, new CilOperand.None()));
        Assert.False(IsPlain(CilOperation.LoadArgument, new CilOperand.Index(0)));
    }

    private static bool IsPlain(MethodInstanceModel method) => IsPlain(CilOperation.Call, new CilOperand.MethodInstance(method));

    private static bool IsPlain(CilOperation operation, CilOperand operand) =>
        new PlainProviderClassifier(new OperandMethods()).IsPlain(new(0, 1, operation, operand));
}
