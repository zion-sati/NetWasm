// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static ClosedTypeShapes;

public sealed class KnownTypeObjectReaderTests
{
    private static readonly CliTypeIdentity Known = Type(isValueType: false);
    private static readonly CliTypeIdentity Open = CliTypeIdentity.GenericParameter(method: false, 0);

    [Fact]
    public void ATypeofAndAGetTypeOfOnePossibleTypeNameTheirType()
    {
        Assert.Equal(Known, Read(CilOperation.MaterializeType, new CilOperand.TypeIdentity(Known)));
        Assert.Equal(Known, Read(CilOperation.GetObjectType, new CilOperand.ExactType(Known)));
    }

    [Fact]
    public void AnOpenTypeAnUnknownObjectOrAnotherInstructionNamesNone()
    {
        Assert.Null(Read(CilOperation.MaterializeType, new CilOperand.TypeIdentity(Open)));
        Assert.Null(Read(CilOperation.GetObjectType, new CilOperand.ExactType(Open)));
        Assert.Null(Read(CilOperation.MaterializeType, new CilOperand.None()));
        Assert.Null(Read(CilOperation.GetObjectType, new CilOperand.None()));
        Assert.Null(Read(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Known)));
        Assert.Throws<ArgumentNullException>(() => new KnownTypeObjectReader().Read(null!));
    }

    private static CliTypeIdentity? Read(CilOperation operation, CilOperand operand) =>
        new KnownTypeObjectReader().Read(new(0, 1, operation, operand));
}
