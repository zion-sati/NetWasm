// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

public sealed class TypeTestPlannerTests
{
    [Fact]
    public void FactoryCreatesPlannerWithNullableSupport()
    {
        var target = CreateReferenceType("Marker");
        var planner = new TypeTestPlannerFactory(new NullableTypeResolver()).Create(
            new RecordingTypeOperandResolver(target),
            new FixedRelationshipClassifier(isAssignmentCompatible: true),
            UnboundedTypeRelationshipKeys.Instance,
            ProgramTypesPolicy.Closed);

        Assert.IsType<TypeTestPlanner>(planner);
    }

    // No test of a program a patch may add types to knows every type that passes it: it has no site, so it asks the
    // runtime.
    [Fact]
    public void AProgramOpenToMoreTypesPlansNoSite()
    {
        var target = CreateReferenceType("Marker");
        var factory = new TypeTestPlannerFactory(new NullableTypeResolver());
        var planner = Create(ProgramTypesPolicy.Open);

        Assert.Empty(planner.Build(
            [CreateManagedMethodBody([CreateTypeInstruction(CilOperation.UnboxAny)], instance: CreateMethodInstance(target))],
            [CreateReferenceType("MarkerImplementation")]));
        Assert.Throws<ArgumentOutOfRangeException>("programTypes", () => Create((ProgramTypesPolicy)2));

        ITypeTestPlanner Create(ProgramTypesPolicy programTypes) => factory.Create(
            new RecordingTypeOperandResolver(target),
            new FixedRelationshipClassifier(isAssignmentCompatible: true),
            UnboundedTypeRelationshipKeys.Instance,
            programTypes);
    }

    [Fact]
    public void BuildPlansReferenceSpecializedUnboxAnySites()
    {
        var target = CreateReferenceType("Marker");
        var allocated = CreateReferenceType("MarkerImplementation");
        var laterAllocated = CreateReferenceType("ZMarkerImplementation");
        var method = CreateMethodInstance(target);
        var instruction = CreateTypeInstruction(CilOperation.UnboxAny);
        var typeOperands = new RecordingTypeOperandResolver(target);
        var planner = CreatePlanner(
            typeOperands,
            new FixedRelationshipClassifier(isAssignmentCompatible: true));

        var sites = planner.Build(
            [CreateManagedMethodBody([instruction], instance: method)],
            [laterAllocated, allocated]);

        var site = Assert.Single(sites).Value;
        Assert.Equal(target, site.TargetType);
        Assert.Collection(
            site.MatchingTypes,
            first => Assert.Same(allocated, first),
            second => Assert.Same(laterAllocated, second));
        Assert.Same(method, typeOperands.LastMethod);
        Assert.Equal(1, typeOperands.CallCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SitesClassifyOnlyTheAllocatedTypesTheirTargetKeyCanMatch(bool unboundedTarget)
    {
        var target = CreateReferenceType("Marker");
        var filed = CreateReferenceType("Filed");
        var unfiled = CreateReferenceType("Unfiled");
        var open = CreateReferenceType("Open");
        var keys = new KeyTable(new()
        {
            [target] = new("marker", new HashSet<string> { "marker" }, unboundedTarget),
            [filed] = new("filed", new HashSet<string> { "filed", "marker" }, false),
            [unfiled] = new("unfiled", new HashSet<string> { "unfiled" }, false),
            [open] = new("open", new HashSet<string>(), true),
        });
        var planner = new TypeTestPlanner(
            new RecordingTypeOperandResolver(target),
            new FixedRelationshipClassifier(isAssignmentCompatible: true),
            keys,
            new NullableTypeResolver());

        var site = Assert.Single(planner.Build(
            [CreateManagedMethodBody([CreateTypeInstruction(CilOperation.CastClass)],
                instance: CreateMethodInstance(target))],
            [unfiled, filed, open])).Value;

        Assert.Equal(unboundedTarget ? [filed, open, unfiled] : [filed, open], site.MatchingTypes);
    }

    // Sites that test the same target share its matching types, classified once.
    [Fact]
    public void SitesWithTheSameTargetClassifyItsCandidatesOnce()
    {
        var target = CreateReferenceType("Marker");
        var classifier = new FixedRelationshipClassifier(isAssignmentCompatible: true);
        var planner = CreatePlanner(new RecordingTypeOperandResolver(target), classifier);
        var allocated = new[] { CreateReferenceType("First"), CreateReferenceType("Second"), target };

        var sites = planner.Build(
            [CreateManagedMethodBody(
                [
                    CreateTypeInstruction(CilOperation.CastClass, offset: 0),
                    CreateTypeInstruction(CilOperation.IsInstance, offset: 1),
                    CreateTypeInstruction(CilOperation.CastClass, offset: 2),
                ],
                instance: CreateMethodInstance(target))],
            allocated);

        Assert.Equal(3, sites.Count);
        Assert.Equal(allocated.Length, classifier.CallCount);
        Assert.All(sites.Values, site => Assert.Equal(
            allocated.OrderBy(type => type.CanonicalName, StringComparer.Ordinal), site.MatchingTypes));
    }

    private sealed class KeyTable(Dictionary<CliTypeIdentity, TypeRelationshipKeys> keys) : ITypeRelationshipKeyResolver
    {
        public TypeRelationshipKeys Resolve(CliTypeIdentity type) => keys[type];
    }

    [Fact]
    public void PlanIncludesGenericVarianceCompatibleRuntimeTypes()
    {
        var target = CreateReferenceType("Marker");
        var allocated = CreateReferenceType("MarkerImplementation");
        var laterAllocated = CreateReferenceType("ZMarkerImplementation");
        var method = CreateMethodInstance(target);
        var instruction = CreateTypeInstruction(CilOperation.UnboxAny);
        var typeOperands = new RecordingTypeOperandResolver(target);
        var planner = CreatePlanner(
            typeOperands,
            new VarianceRelationshipClassifier());

        var sites = planner.Build(
            [CreateManagedMethodBody([instruction], instance: method)],
            [laterAllocated, allocated]);

        var site = Assert.Single(sites).Value;
        Assert.Equal(target, site.TargetType);
        Assert.Collection(
            site.MatchingTypes,
            first => Assert.Same(allocated, first),
            second => Assert.Same(laterAllocated, second));
        Assert.Same(method, typeOperands.LastMethod);
        Assert.Equal(1, typeOperands.CallCount);
    }

    [Fact]
    public void BuildOmitsValueSpecializedUnboxAnySites()
    {
        var target = CliTypeIdentity.Primitive("Int32", CliValueKind.I4);
        var method = CreateMethodInstance(target);
        var typeOperands = new RecordingTypeOperandResolver(target);
        var relationships = new FixedRelationshipClassifier(isAssignmentCompatible: true);
        var planner = CreatePlanner(typeOperands, relationships);

        var sites = planner.Build(
            [CreateManagedMethodBody(
                [CreateTypeInstruction(CilOperation.UnboxAny)],
                instance: method)],
            [target]);

        Assert.Empty(sites);
        Assert.Equal(1, typeOperands.CallCount);
        Assert.Equal(0, relationships.CallCount);
    }

    [Fact]
    public void BuildRetainsCastClassAndIsInstanceSites()
    {
        var target = CreateReferenceType("Marker");
        var method = CreateMethodInstance(target);
        var typeOperands = new RecordingTypeOperandResolver(target);
        var planner = CreatePlanner(
            typeOperands,
            new FixedRelationshipClassifier(isAssignmentCompatible: false));
        var instructions = new[]
        {
            CreateTypeInstruction(CilOperation.CastClass, offset: 0),
            CreateTypeInstruction(CilOperation.IsInstance, offset: 1),
        };

        var sites = planner.Build(
            [CreateManagedMethodBody(instructions, instance: method)],
            []);

        Assert.Equal(2, sites.Count);
        Assert.All(sites.Values, site => Assert.Empty(site.MatchingTypes));
        Assert.Equal(2, typeOperands.CallCount);
    }

    [Fact]
    public void BuildIgnoresInstructionsOutsideTheTypeTestFamily()
    {
        var target = CreateReferenceType("Marker");
        var typeOperands = new RecordingTypeOperandResolver(target);
        var planner = CreatePlanner(
            typeOperands,
            new FixedRelationshipClassifier(isAssignmentCompatible: true));

        var sites = planner.Build(
            [CreateManagedMethodBody(
                [new CilInstruction(0, 1, CilOperation.DefaultValue, new CilOperand.TypeIdentity(target))])],
            [target]);

        Assert.Empty(sites);
        Assert.Equal(0, typeOperands.CallCount);
    }

    [Fact]
    public void BuildMatchesNullableMembershipAgainstTheBoxedUnderlyingType()
    {
        var underlying = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var nullable = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(
                new AssemblyIdentity("System.Private.CoreLib"),
                "System",
                "Nullable`1",
                true),
            [underlying]);
        var method = CreateMethodInstance(nullable);
        var typeOperands = new RecordingTypeOperandResolver(nullable);
        var relationships = new RecordingRelationshipClassifier(underlying);
        var planner = CreatePlanner(typeOperands, relationships);

        var sites = planner.Build(
            [CreateManagedMethodBody(
                [CreateTypeInstruction(CilOperation.IsInstance)],
                instance: method)],
            [underlying]);

        var site = Assert.Single(sites).Value;
        Assert.Equal(nullable, site.TargetType);
        Assert.Equal(underlying, Assert.Single(site.MatchingTypes));
        Assert.Equal(underlying, relationships.LastTarget);
    }

    private static ManagedMethodBody CreateManagedMethodBody(
        IEnumerable<CilInstruction> instructions,
        MethodInstanceModel? instance = null)
    {
        var body = instructions.ToArray();
        var returnOffset = body.Max(static instruction => instruction.Offset) + 1;

        return ValidationTestData.ManagedMethodBody(
            [.. body, new CilInstruction(
                returnOffset,
                returnOffset + 1,
                CilOperation.Return,
                new CilOperand.None())],
            instance: instance);
    }

    private static CilInstruction CreateTypeInstruction(CilOperation operation, int offset = 0) =>
        new(
            offset,
            offset + 1,
            operation,
            new CilOperand.TypeIdentity(CliTypeIdentity.GenericParameter(method: true, index: 0)));

    private static MethodInstanceModel CreateMethodInstance(CliTypeIdentity methodArgument)
    {
        var assembly = new AssemblyIdentity("TypeTestPlannerTests");
        var definition = new MethodDefinitionModel(
            new EntityKey(assembly, 1),
            new EntityKey(assembly, 2),
            "Cast",
            true,
            new MethodSignatureModel(CliValueKind.ManagedReference, []),
            0);
        return new(
            definition,
            CreateReferenceType("DeclaringType"),
            [methodArgument],
            definition.Signature);
    }

    private static CliTypeIdentity CreateReferenceType(string name) =>
        CliTypeIdentity.Named(
            new AssemblyIdentity("TypeTestPlannerTests"),
            "TypeTestPlannerTests",
            name,
            isValueType: false,
            CliValueKind.ManagedReference);

    private static ITypeTestPlanner ThroughContract(ITypeTestPlanner planner) => planner;

    private static ITypeTestPlanner CreatePlanner(
        ITypeOperandResolver typeOperands,
        ITypeRelationshipClassifier relationships) =>
        ThroughContract(new TypeTestPlanner(
            typeOperands,
            relationships,
            UnboundedTypeRelationshipKeys.Instance,
            new NullableTypeResolver()));

    private sealed class RecordingTypeOperandResolver(CliTypeIdentity result) : ITypeOperandResolver
    {
        public int CallCount { get; private set; }

        public MethodInstanceModel? LastMethod { get; private set; }

        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance)
        {
            CallCount++;
            LastMethod = methodInstance;
            return result;
        }
    }

    private sealed class FixedRelationshipClassifier(bool isAssignmentCompatible) :
        ITypeRelationshipClassifier
    {
        public int CallCount { get; private set; }

        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target)
        {
            CallCount++;
            return new((isAssignmentCompatible
                    ? TypeRelationshipCharacteristics.Hierarchy
                    : TypeRelationshipCharacteristics.None));
        }
    }

    private sealed class RecordingRelationshipClassifier(
        CliTypeIdentity compatibleType) : ITypeRelationshipClassifier
    {
        public CliTypeIdentity? LastTarget { get; private set; }

        public TypeRelationship Classify(
            CliTypeIdentity candidate,
            CliTypeIdentity target)
        {
            LastTarget = target;
            return new(candidate == compatibleType && target == compatibleType
                ? TypeRelationshipCharacteristics.Hierarchy
                : TypeRelationshipCharacteristics.None);
        }
    }

    private sealed class VarianceRelationshipClassifier :
        ITypeRelationshipClassifier
    {
        public int CallCount { get; private set; }

        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target)
        {
            CallCount++;
            return new(TypeRelationshipCharacteristics.GenericVariance);
        }
    }
}
