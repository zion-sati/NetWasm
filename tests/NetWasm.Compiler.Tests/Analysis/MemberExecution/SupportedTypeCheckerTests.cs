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
    public void ANativeIntegerIsConstructibleWithoutAskingAboutStructs()
    {
        var f = new ExecutionPlannerFixture();
        var structs = new TypeAnswers(false);

        Assert.True(Check(f, structs, CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt)));
        Assert.Empty(structs.Asked);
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
    private static readonly CliTypeIdentity Pair = Type("Pair", valueType: true);

    private static bool Check(ExecutionPlannerFixture f, TypeAnswers structs, CliTypeIdentity type) =>
        new SupportedParameterChecker(structs, f).Check(type);

    [Theory]
    [InlineData(CliValueKind.ManagedReference)]
    [InlineData(CliValueKind.I4)]
    [InlineData(CliValueKind.I8)]
    [InlineData(CliValueKind.F4)]
    [InlineData(CliValueKind.F8)]
    [InlineData(CliValueKind.NativeInt)]
    [InlineData(CliValueKind.V128)]
    public void AReferenceANumberOrAVectorIsSupportedWithoutAskingAboutStructs(CliValueKind kind)
    {
        var structs = new TypeAnswers(false);

        Assert.True(Check(new(), structs, CliTypeIdentity.FromStackKind(kind)));
        Assert.Empty(structs.Asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnythingElseIsSupportedWhenTheStructCheckSupportsIt(bool supported)
    {
        var structs = new TypeAnswers(supported);

        Assert.Equal(supported, Check(new(), structs, Pair));
        Assert.Equal([Pair], structs.Asked);
    }

    // The struct check refuses a pointer, which has a native integer's kind, and an open vector.
    [Fact]
    public void APointerOrAVectorWithGenericParametersIsAskedAboutAsAStruct()
    {
        var structs = new TypeAnswers(false);
        var function = CliTypeIdentity.FunctionPointer(new(0, 0, 0, MethodSignatureModel.Create(MemberExecutionFixtures.Void, [])));
        CliTypeIdentity[] refused = [CliTypeIdentity.UnmanagedPointer(Scalar), function, OpenVector()];

        Assert.All(refused, type => Assert.False(Check(new(), structs, type)));
        Assert.Equal(refused, structs.Asked);
    }

    private static CliTypeIdentity OpenVector() => CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "Fixture", "Vector`1", isValueType: true, CliValueKind.V128), [CliTypeIdentity.GenericParameter(true, 0)]);

    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.I8, true)]
    [InlineData(CliValueKind.F4, true)]
    [InlineData(CliValueKind.F8, true)]
    [InlineData(CliValueKind.NativeInt, true)]
    [InlineData(CliValueKind.V128, true)]
    [InlineData(CliValueKind.ManagedAddress, false)]
    public void ANullableIsSupportedWhenItsValueIs(CliValueKind underlying, bool supported)
    {
        var f = new ExecutionPlannerFixture();
        f.NullableTypes[Pair] = CliTypeIdentity.FromStackKind(underlying);

        Assert.Equal(supported, Check(f, new(false), Pair));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ANullableOfAStructIsSupportedWhenTheStructIs(bool supported)
    {
        var f = new ExecutionPlannerFixture();
        var structs = new TypeAnswers(supported);
        f.NullableTypes[Pair] = Type("Point", valueType: true);

        Assert.Equal(supported, Check(f, structs, Pair));
        Assert.Equal([Type("Point", valueType: true)], structs.Asked);
    }

    // The struct check refuses it, as it refuses every open type.
    [Fact]
    public void ANullableWithGenericParametersIsAskedAboutAsAStruct()
    {
        var f = new ExecutionPlannerFixture();
        var structs = new TypeAnswers(false);
        var open = MemberExecutionFixtures.OpenGeneric("Nullable`1");
        f.NullableTypes[open] = Scalar;

        Assert.False(Check(f, structs, open));
        Assert.Equal([open], structs.Asked);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new SupportedParameterChecker(null!, new ExecutionPlannerFixture()));
        Assert.Throws<ArgumentNullException>(() => new SupportedParameterChecker(new TypeAnswers(true), null!));
    }
}

public sealed class SupportedReceiverCheckerTests
{
    private static readonly CliTypeIdentity Maybe = Type("Maybe", valueType: true);

    private static bool Check(ExecutionPlannerFixture f, bool owner, TypeAnswers parameters, CliTypeIdentity type) =>
        new SupportedReceiverChecker(new TypeAnswers(owner), parameters, f).Check(type);

    [Fact]
    public void AMembersOwnerIsAReceiver()
    {
        var parameters = new TypeAnswers(false);

        Assert.True(Check(new(), owner: true, parameters, Maybe));
        Assert.Empty(parameters.Asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ANullableIsAReceiverWhenAParameterMayBeIt(bool supported)
    {
        var f = new ExecutionPlannerFixture();
        f.NullableTypes[Maybe] = Scalar;

        Assert.Equal(supported, Check(f, owner: false, new(supported), Maybe));
    }

    [Fact]
    public void AStructNoMemberCanBelongToIsNoReceiver() =>
        Assert.False(Check(new(), owner: false, new(true), Maybe));

    [Fact]
    public void AnOpenNullableIsNoReceiver()
    {
        var f = new ExecutionPlannerFixture();
        var open = MemberExecutionFixtures.OpenGeneric("Nullable`1");
        f.NullableTypes[open] = Scalar;

        Assert.False(Check(f, owner: false, new(true), open));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var f = new ExecutionPlannerFixture();
        var answers = new TypeAnswers(true);

        Assert.Throws<ArgumentNullException>("owners", () => new SupportedReceiverChecker(null!, answers, f));
        Assert.Throws<ArgumentNullException>("parameters", () => new SupportedReceiverChecker(answers, null!, f));
        Assert.Throws<ArgumentNullException>("nullableTypes", () => new SupportedReceiverChecker(answers, answers, null!));
    }
}
