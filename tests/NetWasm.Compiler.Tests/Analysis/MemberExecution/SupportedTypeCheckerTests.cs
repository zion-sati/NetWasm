// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests.Analysis.MemberExecution;

public sealed class SupportedOwnerCheckerTests
{
    private static readonly CliTypeIdentity Pair = Type("Pair", valueType: true);

    [Fact]
    public void AReferenceTypeIsSupportedWithoutAskingAboutStructs()
    {
        var structs = new TypeAnswers(false);

        Assert.True(new SupportedOwnerChecker(structs).Check(Type("Reference")));
        Assert.Empty(structs.Asked);
    }

    [Fact]
    public void AValueTypeOnAnotherStackIsSupportedWithoutAskingAboutStructs()
    {
        var structs = new TypeAnswers(false);
        var enumLike = CliTypeIdentity.Named(Assembly, "Fixture", "Flags", isValueType: true, CliValueKind.I4);

        Assert.True(new SupportedOwnerChecker(structs).Check(enumLike));
        Assert.Empty(structs.Asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStructIsSupportedWhenTheStructCheckSupportsIt(bool supported)
    {
        var structs = new TypeAnswers(supported);

        Assert.Equal(supported, new SupportedOwnerChecker(structs).Check(Pair));
        Assert.Equal([Pair], structs.Asked);
    }

    [Fact]
    public void ATypeWithGenericParametersIsNotSupported()
    {
        var structs = new TypeAnswers(true);

        Assert.False(new SupportedOwnerChecker(structs).Check(MemberExecutionFixtures.OpenGeneric("Box`1", valueType: false)));
        Assert.Empty(structs.Asked);
    }

    [Fact]
    public void RejectsAMissingStructCheck() =>
        Assert.Throws<ArgumentNullException>(() => new SupportedOwnerChecker(null!));
}

public sealed class ConstructibleTypeCheckerTests
{
    private static readonly CliTypeIdentity Pair = Type("Pair", valueType: true);

    private static bool Check(ExecutionPlannerFixture f, TypeAnswers structs, CliTypeIdentity type) =>
        new ConstructibleTypeChecker(structs, f).Check(type);

    [Fact]
    public void ATypeWithGenericParametersIsNotConstructible()
    {
        var f = new ExecutionPlannerFixture();

        Assert.False(Check(f, new TypeAnswers(true), MemberExecutionFixtures.OpenGeneric("Box`1", valueType: false)));
    }

    [Fact]
    public void AStringIsNotConstructible()
    {
        var f = new ExecutionPlannerFixture();
        var text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

        Assert.False(Check(f, new TypeAnswers(true), text));
        Assert.Empty(f.DefinitionLookups);
    }

    [Fact]
    public void ATypeThatIsNeitherNamedNorInstantiatedNorPrimitiveIsNotConstructible()
    {
        var f = new ExecutionPlannerFixture();

        Assert.False(Check(f, new TypeAnswers(true), CliTypeIdentity.SzArray(Scalar)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStructIsConstructibleWhenTheStructCheckSupportsIt(bool supported)
    {
        var f = new ExecutionPlannerFixture();
        var structs = new TypeAnswers(supported);

        Assert.Equal(supported, Check(f, structs, Pair));
        Assert.Equal([Pair], structs.Asked);
        Assert.Empty(f.DefinitionLookups);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void AClassIsConstructibleWhenItIsNeitherAbstractNorAnInterface(bool isAbstract, bool isInterface, bool constructible)
    {
        var f = new ExecutionPlannerFixture();
        var type = Type("Widget");
        f.Definitions[type] = MemberExecutionFixtures.Definition(1, "Widget") with { IsAbstract = isAbstract, IsInterface = isInterface };

        Assert.Equal(constructible, Check(f, new TypeAnswers(false), type));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var f = new ExecutionPlannerFixture();

        Assert.Throws<ArgumentNullException>(() => new ConstructibleTypeChecker(null!, f));
        Assert.Throws<ArgumentNullException>(() => new ConstructibleTypeChecker(new TypeAnswers(true), null!));
    }
}

public sealed class SupportedParameterCheckerTests
{
    [Theory]
    [InlineData(CliValueKind.ManagedReference)]
    [InlineData(CliValueKind.I4)]
    [InlineData(CliValueKind.I8)]
    [InlineData(CliValueKind.F4)]
    [InlineData(CliValueKind.F8)]
    public void AReferenceOrAnIntegerOrFloatIsSupportedWithoutAskingAboutStructs(CliValueKind kind)
    {
        var structs = new TypeAnswers(false);

        Assert.True(new SupportedParameterChecker(structs).Check(CliTypeIdentity.FromStackKind(kind)));
        Assert.Empty(structs.Asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnythingElseIsSupportedWhenTheStructCheckSupportsIt(bool supported)
    {
        var structs = new TypeAnswers(supported);
        var type = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);

        Assert.Equal(supported, new SupportedParameterChecker(structs).Check(type));
        Assert.Equal([type], structs.Asked);
    }

    [Fact]
    public void RejectsAMissingStructCheck() =>
        Assert.Throws<ArgumentNullException>(() => new SupportedParameterChecker(null!));
}

public sealed class SupportedResultCheckerTests
{
    private static readonly CliTypeIdentity Pair = Type("Pair", valueType: true);

    private static bool Check(ExecutionPlannerFixture f, bool parameters, CliTypeIdentity type) =>
        new SupportedResultChecker(new TypeAnswers(parameters), f).Check(type);

    [Fact]
    public void WhatAParameterMayBeIsAResultWithoutAskingAboutNullables()
    {
        var f = new ExecutionPlannerFixture();

        Assert.True(Check(f, parameters: true, Pair));
    }

    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.I8, true)]
    [InlineData(CliValueKind.F4, true)]
    [InlineData(CliValueKind.F8, true)]
    [InlineData(CliValueKind.NativeInt, false)]
    public void ANullableOfAnIntegerOrFloatIsAResult(CliValueKind underlying, bool supported)
    {
        var f = new ExecutionPlannerFixture();
        f.NullableTypes[Pair] = CliTypeIdentity.FromStackKind(underlying);

        Assert.Equal(supported, Check(f, parameters: false, Pair));
    }

    [Fact]
    public void AStructThatIsNoNullableIsNoResultWhenAParameterMayNotBeIt()
    {
        var f = new ExecutionPlannerFixture();

        Assert.False(Check(f, parameters: false, Pair));
    }

    [Fact]
    public void ATypeThatIsNoStructIsNoResultWhenAParameterMayNotBeIt()
    {
        var f = new ExecutionPlannerFixture();
        f.NullableTypes[Type("Reference")] = Scalar;

        Assert.False(Check(f, parameters: false, Type("Reference")));
    }

    [Fact]
    public void ANullableWithGenericParametersIsNoResult()
    {
        var f = new ExecutionPlannerFixture();
        var open = MemberExecutionFixtures.OpenGeneric("Nullable`1");
        f.NullableTypes[open] = Scalar;

        Assert.False(Check(f, parameters: false, open));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var f = new ExecutionPlannerFixture();

        Assert.Throws<ArgumentNullException>(() => new SupportedResultChecker(null!, f));
        Assert.Throws<ArgumentNullException>(() => new SupportedResultChecker(new TypeAnswers(true), null!));
    }
}
