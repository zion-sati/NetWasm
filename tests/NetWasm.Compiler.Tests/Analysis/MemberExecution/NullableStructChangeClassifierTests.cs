// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests.Analysis.MemberExecution;

// The interpreter guards the struct in a nullable only where a tree names one of Object's methods that a struct runs.
public sealed class NullableStructChangeClassifierTests
{
    private static readonly CliTypeIdentity Pair = Type("Pair", valueType: true);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    private readonly ExecutionPlannerFixture _f = new();

    private bool MayChange(MemberExecutionPlan plan) => new NullableStructChangeClassifier(new StructChangeClassifier(_f)).MayChange(plan);

    private static MemberExecutionPlan Plan(MethodInstanceModel method, params CliTypeIdentity[] receivers) => MemberExecutionPlan.Empty with
    {
        Methods = ImmutableDictionary<string, MemberMethodExecutionPlan>.Empty.Add(method.CanonicalName,
            new(method, method, receivers.Length != 0, [.. receivers.Select(receiver => new DispatchTargetModel(receiver, method))])),
    };

    [Fact]
    public void OneOfObjectsMethodsMayChangeTheStructItRunsOn()
    {
        var method = _f.Method(1, "ToString", Object, isVirtual: true);

        Assert.True(MayChange(Plan(method, Type("Widget"), Pair)));
        Assert.False(MayChange(Plan(method, Type("Widget"))));
        Assert.False(MayChange(Plan(method)));
    }

    [Fact]
    public void AStructsOwnMethodAndAnInterfacesRunOnACopyOfIt()
    {
        Assert.False(MayChange(Plan(_f.Method(1, "Move", Pair))));
        Assert.False(MayChange(Plan(_f.Method(2, "Move", Type("IMove"), isAbstract: true, isVirtual: true), Pair)));
    }

    [Fact]
    public void AStructsFieldIsAssignedOutsideItsNullable()
    {
        var field = MemberExecutionFixtures.Field(isStatic: false, owner: Pair);

        Assert.False(MayChange(MemberExecutionPlan.Empty with
        {
            Fields = ImmutableDictionary<string, FieldInstanceModel>.Empty.Add(field.CanonicalName, field),
        }));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("changes", () => new NullableStructChangeClassifier(null!));
        Assert.Throws<ArgumentNullException>("plan", () => MayChange(null!));
    }
}
