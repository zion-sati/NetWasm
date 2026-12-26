// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;
using static NetWasm.Compiler.Tests.Analysis.TypeFacts.TypeFactTestKit;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class NewObjectTypeReaderTests
{
    [Fact]
    public void AnObjectHasTheClassItIsCreatedWith()
    {
        Assert.Equal(Square, Read(CilOperation.NewObject));
        Assert.Equal(Square, Read(CilOperation.Box, new CilOperand.TypeIdentity(Point)));
        Assert.Null(Read(CilOperation.NewObject, created: false));
    }

    [Fact]
    public void ABoxThatMayBeNullHasNone()
    {
        Assert.Null(Read(CilOperation.Box, new CilOperand.TypeIdentity(NullableInt)));
        Assert.Null(Read(CilOperation.Box, new CilOperand.TypeIdentity(CliTypeIdentity.GenericParameter(method: true, 0))));
    }

    [Fact]
    public void ItsServicesAndInputsAreRequired()
    {
        var body = Body(Method("M", 1, 0), Row(CilOperation.Return, 0));
        var reader = new NewObjectTypeReader(new Created(Square), new Nullables());

        Assert.Throws<ArgumentNullException>(() => new NewObjectTypeReader(null!, new Nullables()));
        Assert.Throws<ArgumentNullException>(() => new NewObjectTypeReader(new Created(Square), null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, body.Instructions[0]));
        Assert.Throws<ArgumentNullException>(() => reader.Read(body, null!));
    }

    private static CliTypeIdentity? Read(CilOperation operation, CilOperand? operand = null, bool created = true)
    {
        var body = Body(Method("M", 1, 0), Row(operation, 0, operand));
        return new NewObjectTypeReader(new Created(created ? Square : null), new Nullables()).Read(body, body.Instructions[0]);
    }

    private sealed class Created(CliTypeIdentity? type) : ICreatedTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction) => type;
    }
}
