// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;
using static NetWasm.Compiler.Tests.Analysis.TypeFacts.TypeFactTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

public sealed class CreatedTypeReaderTests
{
    [Fact]
    public void ANewObjectALiteralAndABoxHaveTheirExactClass()
    {
        Assert.Equal(Square, Read(CilOperation.NewObject, Constructor(Square)));
        Assert.Equal(Text, Read(CilOperation.LoadString));
        Assert.Equal(Point, Read(CilOperation.Box, new CilOperand.TypeIdentity(Point)));
        Assert.Equal(Int, Read(CilOperation.Box, new CilOperand.TypeIdentity(NullableInt)));
    }

    [Fact]
    public void ATypeParameterIsTheBodysOwnArgument()
    {
        var parameter = CliTypeIdentity.GenericParameter(method: true, 0);

        Assert.Equal(Point, Read(CilOperation.Box, new CilOperand.TypeIdentity(parameter), [Point]));
        Assert.Null(Read(CilOperation.Box, new CilOperand.TypeIdentity(parameter)));
        Assert.Null(Read(CilOperation.Box, new CilOperand.TypeIdentity(parameter), hasInstance: false));
    }

    [Fact]
    public void AnythingElseCreatesNoObjectOfAKnownClass()
    {
        Assert.Null(Read(CilOperation.NewObject, Constructor(Point)));
        Assert.Null(Read(CilOperation.NewObject, Constructor(CliTypeIdentity.Array(Square, 2))));
        Assert.Null(Read(CilOperation.NewObject));
        Assert.Null(Read(CilOperation.Box, new CilOperand.TypeIdentity(Square)));
        Assert.Null(Read(CilOperation.LoadNull));
        Assert.Null(Read(CilOperation.NewArray, new CilOperand.TypeIdentity(Square)));
    }

    [Fact]
    public void ItsServicesAndInputsAreRequired()
    {
        var body = Body(Method("M", 1, 0), Row(CilOperation.Return, 0));

        Assert.Throws<ArgumentNullException>(() => new CreatedTypeReader(null!, new Nullables()));
        Assert.Throws<ArgumentNullException>(() => new CreatedTypeReader(Resolver.Instance, null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, body.Instructions[0]));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(body, null!));
    }

    private static CreatedTypeReader Reader() => new(Resolver.Instance, new Nullables());

    private static CilOperand.MethodInstance Constructor(CliTypeIdentity type) =>
        new(Method(".ctor", 9, 0, isStatic: false, declaringType: type, returns: false));

    private static CliTypeIdentity? Read(CilOperation operation, CilOperand? operand = null,
        ImmutableArray<CliTypeIdentity>? arguments = null, bool hasInstance = true)
    {
        var body = Body(Method("M", 1, 0) with { MethodArguments = arguments ?? [] }, Row(operation, 0, operand));
        return Reader().Read(hasInstance ? body : body with { MethodInstance = null }, body.Instructions[0]);
    }
}
