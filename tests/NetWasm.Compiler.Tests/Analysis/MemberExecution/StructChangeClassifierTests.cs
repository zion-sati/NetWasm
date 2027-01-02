// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests.Analysis.MemberExecution;

public sealed class StructChangeClassifierTests
{
    private static readonly CliTypeIdentity Pair = Type("Pair", valueType: true);
    private static readonly CliTypeIdentity Widget = Type("Widget");

    private readonly ExecutionPlannerFixture _f = new();

    private bool Method(MethodInstanceModel method, params CliTypeIdentity[] receivers) => new StructChangeClassifier(_f).MayChange(
        MemberExecutionPlan.Empty with
        {
            Methods = ImmutableDictionary<string, MemberMethodExecutionPlan>.Empty.Add(method.CanonicalName,
                new(method, method, receivers.Length != 0, [.. receivers.Select(receiver => new DispatchTargetModel(receiver, method))])),
        });

    private bool Field(FieldInstanceModel field) => new StructChangeClassifier(_f).MayChange(
        MemberExecutionPlan.Empty with
        {
            Fields = ImmutableDictionary<string, FieldInstanceModel>.Empty.Add(field.CanonicalName, field),
        });

    [Fact]
    public void APlanWithNoMemberChangesNothing() =>
        Assert.False(new StructChangeClassifier(_f).MayChange(MemberExecutionPlan.Empty));

    [Fact]
    public void AStructsOwnMethodMayChangeIt() => Assert.True(Method(_f.Method(1, "Move", Pair)));

    [Fact]
    public void AClasssMethodChangesNoStruct() => Assert.False(Method(_f.Method(1, "Move", Widget)));

    [Fact]
    public void AStructsStaticMethodAndConstructorChangeNoStructInPlace()
    {
        Assert.False(Method(_f.Method(1, "Create", Pair, isStatic: true)));
        Assert.False(Method(_f.Method(2, ".ctor", Pair)));
    }

    [Fact]
    public void AnEnumsMethodChangesNothing() => Assert.False(Method(
        _f.Method(1, "Move", CliTypeIdentity.Named(Assembly, "Fixture", "Flags", isValueType: true, CliValueKind.I4))));

    [Fact]
    public void ANullablesMethodChangesNothing()
    {
        _f.NullableTypes[Pair] = Scalar;

        Assert.False(Method(_f.Method(1, "GetValueOrDefault", Pair)));
    }

    [Fact]
    public void ADispatchedMethodMayChangeTheStructThatImplementsIt()
    {
        var method = _f.Method(1, "Move", Type("IMove"), isAbstract: true, isVirtual: true);

        Assert.False(Method(method, Widget));
        Assert.True(Method(method, Widget, Pair));
    }

    [Fact]
    public void AStructsInstanceFieldMayBeAssigned()
    {
        Assert.True(Field(MemberExecutionFixtures.Field(isStatic: false, owner: Pair)));
        Assert.False(Field(MemberExecutionFixtures.Field(isStatic: true, owner: Pair)));
        Assert.False(Field(MemberExecutionFixtures.Field(isStatic: false, owner: Widget)));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new StructChangeClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => new StructChangeClassifier(_f).MayChange(null!));
    }
}
