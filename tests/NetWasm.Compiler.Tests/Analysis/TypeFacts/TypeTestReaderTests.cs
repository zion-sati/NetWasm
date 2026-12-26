// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

public sealed class TypeTestReaderTests
{
    [Theory]
    [InlineData(CilOperation.IsInstance)]
    [InlineData(CilOperation.CastClass)]
    [InlineData(CilOperation.UnboxAny)]
    public void ATestOrCastNamesItsType(CilOperation operation) => Assert.Equal(Square, Read(operation, Square));

    [Fact]
    public void AnUnboxOfAValueAndAnOpenTypeAreNone()
    {
        Assert.Equal(Point, Read(CilOperation.IsInstance, Point));
        Assert.Null(Read(CilOperation.UnboxAny, Point));
        Assert.Null(Read(CilOperation.UnboxAny, CliTypeIdentity.UnmanagedPointer(Point)));
        Assert.Null(Read(CilOperation.IsInstance, CliTypeIdentity.GenericParameter(method: false, 0)));
        Assert.Null(Read(CilOperation.Box, Square));
        Assert.Null(new TypeTestReader().Read(new CilInstruction(0, 1, CilOperation.IsInstance, new CilOperand.None())));
        Assert.Throws<ArgumentNullException>(() => new TypeTestReader().Read(null!));
    }

    private static CliTypeIdentity? Read(CilOperation operation, CliTypeIdentity type) =>
        new TypeTestReader().Read(new CilInstruction(0, 1, operation, new CilOperand.TypeIdentity(type)));
}
