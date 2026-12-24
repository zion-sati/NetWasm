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

public sealed class SupportedStructCheckerTests
{
    private static readonly CliTypeIdentity Pair = Type("Pair", valueType: true);

    private static bool Check(ExecutionPlannerFixture f, CliTypeIdentity type) => new SupportedStructChecker(f, f).Check(type);

    [Fact]
    public void AClosedNamedStructThatIsNeitherNullableNorByRefLikeIsSupported()
    {
        var f = new ExecutionPlannerFixture();
        f.Definitions[Pair] = MemberExecutionFixtures.Definition(1, "Pair", isValueType: true);

        Assert.True(Check(f, Pair));
    }

    [Fact]
    public void AClosedInstantiationOfANamedStructIsSupported()
    {
        var f = new ExecutionPlannerFixture();
        var closed = CliTypeIdentity.GenericInstantiation(Type("Box`1", valueType: true), [Scalar]);
        f.Definitions[closed] = MemberExecutionFixtures.Definition(2, "Box`1", isValueType: true);

        Assert.True(Check(f, closed));
    }

    [Fact]
    public void ANullableIsNotSupported()
    {
        var f = new ExecutionPlannerFixture();
        f.Definitions[Pair] = MemberExecutionFixtures.Definition(1, "Pair", isValueType: true);
        f.NullableTypes[Pair] = Scalar;

        Assert.False(Check(f, Pair));
    }

    [Fact]
    public void AByRefLikeStructIsNotSupported()
    {
        var f = new ExecutionPlannerFixture();
        f.Definitions[Pair] = MemberExecutionFixtures.Definition(1, "Pair", isValueType: true) with { IsByRefLike = true };

        Assert.False(Check(f, Pair));
    }

    [Fact]
    public void AStructWithGenericParametersIsNotSupportedAndIsNotLookedUp()
    {
        var f = new ExecutionPlannerFixture();

        Assert.False(Check(f, MemberExecutionFixtures.OpenGeneric("Box`1")));
        Assert.Empty(f.DefinitionLookups);
    }

    [Fact]
    public void ATypeThatIsNotAStructIsNotSupported()
    {
        var f = new ExecutionPlannerFixture();

        Assert.False(Check(f, Type("Reference")));
        Assert.False(Check(f, Scalar));
    }

    [Fact]
    public void AValueTypeThatNamesNoDefinitionIsNotSupported()
    {
        var f = new ExecutionPlannerFixture();

        Assert.False(Check(f, CliTypeIdentity.Primitive("vector", CliValueKind.ValueType)));
        Assert.Empty(f.DefinitionLookups);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var f = new ExecutionPlannerFixture();

        Assert.Throws<ArgumentNullException>(() => new SupportedStructChecker(null!, f));
        Assert.Throws<ArgumentNullException>(() => new SupportedStructChecker(f, null!));
    }
}
