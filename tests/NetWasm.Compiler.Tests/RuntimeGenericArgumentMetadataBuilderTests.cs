// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests;

public sealed class RuntimeGenericArgumentMetadataBuilderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixtures");

    [Fact]
    public void ConstructorRejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new RuntimeGenericArgumentMetadataBuilder(null!, new()));
        Assert.Throws<ArgumentNullException>(() =>
            new RuntimeGenericArgumentMetadataBuilder(Program(), null!));
    }

    [Fact]
    public void NoDemandLeavesFactsUnchanged()
    {
        var state = new ManagedStaticDataBuildState();
        var boxIdentity = CliTypeIdentity.Named(
            Assembly,
            "Fixtures",
            "Box`1",
            false);
        var boxDefinition = Definition(1, "Box`1", "T");
        state.PendingTypeFacts.Add(Facts(
            boxIdentity,
            boxDefinition,
            typeId: 7));

        new RuntimeGenericArgumentMetadataBuilder(Program(), state).Build();

        Assert.Empty(state.PendingTypeFacts[0].GenericArgumentTypeIds);
        Assert.Empty(state.MetadataTypeDescriptors);
    }

    [Fact]
    public void OpenDefinitionsReceiveOwnerScopedParameterIdentities()
    {
        var state = new ManagedStaticDataBuildState();
        var boxIdentity = CliTypeIdentity.Named(
            Assembly,
            "Fixtures",
            "Box`1",
            false);
        var boxDefinition = Definition(1, "Box`1", "T");
        state.PendingTypeFacts.Add(Facts(
            boxIdentity,
            boxDefinition,
            typeId: 7));
        state.PendingTypeFacts.Add(Facts(
            CliTypeIdentity.Named(Assembly, "Fixtures", "Other`1", false),
            Definition(2, "Other`1", "T"),
            typeId: 8));
        state.PendingTypeFacts.Add(Facts(
            CliTypeIdentity.GenericInstantiation(
                boxIdentity,
                [CliTypeIdentity.GenericParameter(method: false, index: 0)]),
            boxDefinition,
            typeId: 9));
        var program = Program(requiresGenericArguments: true);

        new RuntimeGenericArgumentMetadataBuilder(program, state).Build();

        var firstId = Assert.Single(state.PendingTypeFacts[0].GenericArgumentTypeIds);
        var secondId = Assert.Single(state.PendingTypeFacts[1].GenericArgumentTypeIds);
        var constructedId = Assert.Single(
            state.PendingTypeFacts[2].GenericArgumentTypeIds);
        Assert.NotEqual(firstId, secondId);
        Assert.Equal(firstId, constructedId);
        Assert.Equal(2, state.MetadataTypeDescriptors.Count);
        Assert.All(
            state.MetadataTypeDescriptors,
            descriptor => Assert.Equal(
                CliTypeShape.GenericTypeParameter,
                descriptor.Type.Shape));
        var parameters = state.PendingTypeFacts.Skip(3).ToArray();
        Assert.Equal(2, parameters.Length);
        Assert.All(state.MetadataTypeDescriptors, descriptor => Assert.Equal("T", descriptor.GenericParameterName));
        Assert.NotEqual(
            parameters[0].Identity.CanonicalName,
            parameters[1].Identity.CanonicalName);
    }

    [Fact]
    public void ClosedInstantiationUsesExistingArgumentTypeId()
    {
        var state = new ManagedStaticDataBuildState();
        var argument = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var definitionIdentity = CliTypeIdentity.Named(
            Assembly,
            "Fixtures",
            "Box`1",
            false);
        var definition = Definition(1, "Box`1", "T");
        state.PendingTypeFacts.Add(Facts(argument, Definition(2, "Int32"), typeId: 2));
        state.PendingTypeFacts.Add(Facts(
            CliTypeIdentity.Named(Assembly, "Fixtures", "Ordinary", false),
            Definition(3, "Ordinary"),
            typeId: 4));
        state.PendingTypeFacts.Add(Facts(
            CliTypeIdentity.GenericInstantiation(definitionIdentity, [argument]),
            definition,
            typeId: 3));

        new RuntimeGenericArgumentMetadataBuilder(
            Program(requiresGenericArguments: true),
            state).Build();

        Assert.Empty(state.PendingTypeFacts[0].GenericArgumentTypeIds);
        Assert.Empty(state.PendingTypeFacts[1].GenericArgumentTypeIds);
        Assert.Equal(2, Assert.Single(state.PendingTypeFacts[2].GenericArgumentTypeIds));
        Assert.Empty(state.MetadataTypeDescriptors);
    }

    [Fact]
    public void MissingClosedArgumentDescriptorIsRejected()
    {
        var state = new ManagedStaticDataBuildState();
        var argument = CliTypeIdentity.Named(Assembly, "Fixtures", "Missing", false);
        var definitionIdentity = CliTypeIdentity.Named(
            Assembly,
            "Fixtures",
            "Box`1",
            false);
        state.PendingTypeFacts.Add(Facts(
            CliTypeIdentity.GenericInstantiation(definitionIdentity, [argument]),
            Definition(1, "Box`1", "T"),
            typeId: 3));

        var exception = Assert.Throws<CompilerException>(() =>
            new RuntimeGenericArgumentMetadataBuilder(
                Program(requiresGenericArguments: true),
                state).Build());

        Assert.Equal(DiagnosticCode.RuntimeContract, exception.Diagnostic.Code);
    }

    [Fact]
    public void OpenDefinitionRequiresOneNamePerGenericParameter()
    {
        var state = new ManagedStaticDataBuildState();
        var identity = CliTypeIdentity.Named(Assembly, "Fixtures", "Pair`2", false);
        state.PendingTypeFacts.Add(Facts(
            identity,
            Definition(1, "Pair`2", "T") with { GenericArity = 2 },
            typeId: 1));

        var exception = Assert.Throws<CompilerException>(() =>
            new RuntimeGenericArgumentMetadataBuilder(
                Program(requiresGenericArguments: true),
                state).Build());

        Assert.Equal(DiagnosticCode.RuntimeContract, exception.Diagnostic.Code);
    }

    [Fact]
    public void ConstructedGenericParameterRequiresDefinitionAndValidIndex()
    {
        var identity = CliTypeIdentity.Named(Assembly, "Fixtures", "Box`1", false);
        var openArgument = CliTypeIdentity.GenericParameter(method: false, index: 0);
        var missingDefinition = new ManagedStaticDataBuildState();
        missingDefinition.PendingTypeFacts.Add(Facts(
            CliTypeIdentity.GenericInstantiation(identity, [openArgument]),
            definition: null,
            typeId: 1));

        var missing = Assert.Throws<CompilerException>(() =>
            new RuntimeGenericArgumentMetadataBuilder(
                Program(requiresGenericArguments: true),
                missingDefinition).Build());
        Assert.Equal(DiagnosticCode.RuntimeContract, missing.Diagnostic.Code);

        var invalidIndex = new ManagedStaticDataBuildState();
        invalidIndex.PendingTypeFacts.Add(Facts(
            CliTypeIdentity.GenericInstantiation(
                identity,
                [CliTypeIdentity.GenericParameter(method: false, index: 1)]),
            Definition(1, "Box`1", "T"),
            typeId: 1));

        var invalid = Assert.Throws<CompilerException>(() =>
            new RuntimeGenericArgumentMetadataBuilder(
                Program(requiresGenericArguments: true),
                invalidIndex).Build());
        Assert.Equal(DiagnosticCode.RuntimeContract, invalid.Diagnostic.Code);
    }

    [Fact]
    public void OpenParametersKeepTheirDeclaredNameForTheTypeSymbols()
    {
        var state = new ManagedStaticDataBuildState();
        var identity = CliTypeIdentity.Named(Assembly, "Fixtures", "Box`1", false);
        state.PendingTypeFacts.Add(Facts(
            identity,
            Definition(1, "Box`1", "T"),
            typeId: 1));

        new RuntimeGenericArgumentMetadataBuilder(
            Program(requiresGenericArguments: true),
            state).Build();

        var parameter = Assert.Single(state.MetadataTypeDescriptors);
        Assert.Equal(state.PendingTypeFacts[1].TypeId, parameter.TypeId.Value);
        Assert.Equal("T", parameter.GenericParameterName);
    }

    [Fact]
    public void NamedIdentityWithoutADefinitionHasNoGenericArguments()
    {
        var state = new ManagedStaticDataBuildState();
        state.PendingTypeFacts.Add(Facts(
            CliTypeIdentity.Named(Assembly, "Fixtures", "Missing", false),
            definition: null,
            typeId: 1));

        new RuntimeGenericArgumentMetadataBuilder(
            Program(requiresGenericArguments: true),
            state).Build();

        Assert.Empty(state.PendingTypeFacts[0].GenericArgumentTypeIds);
    }

    [Fact]
    public void AnEditKeepsTheNumbersOfTheRunningProgramsParameters()
    {
        var state = new ManagedStaticDataBuildState();
        var first = CliTypeIdentity.Named(Assembly, "Fixtures", "First`1", false);
        var second = CliTypeIdentity.Named(Assembly, "Fixtures", "Second`1", false);
        state.PendingTypeFacts.Add(Facts(first, Definition(1, "First`1", "T"), typeId: 9));
        state.PendingTypeFacts.Add(Facts(second, Definition(2, "Second`1", "T"), typeId: 1));
        var kept = CliTypeIdentity.ScopedGenericParameter(second.CanonicalName, method: false, index: 0);
        var gone = CliTypeIdentity.ScopedGenericParameter("Gone`1", method: false, index: 0);
        var running = ProgramNumbers.None with
        {
            Types = ImmutableDictionary<string, TypeNumber>.Empty.Add(kept.CanonicalName, new(2, 2)).Add(gone.CanonicalName, new(12, 12)),
        };

        new RuntimeGenericArgumentMetadataBuilder(Program(requiresGenericArguments: true) with { Numbers = running }, state).Build();

        Assert.Equal([13], state.PendingTypeFacts[0].GenericArgumentTypeIds);
        Assert.Equal([2], state.PendingTypeFacts[1].GenericArgumentTypeIds);
    }

    private static PendingRuntimeTypeFacts Facts(
        CliTypeIdentity identity,
        TypeDefinitionModel? definition,
        int typeId) => new(
        identity,
        definition,
        typeId);

    private static ReachableProgram Program(
        bool requiresGenericArguments = false) => new(
        EntryPoint: null,
        Methods: ProgramCollections.EmptyDictionary<EntityKey, NetWasm.Compiler.ControlFlow.ManagedMethodBody>(),
        Types: [],
        Fields: [],
        StaticInitializers: [],
        StringLiterals: [],
        Exports: [],
        AllocatingMethods: [],
        RootMaps: [],
        Finalizers: [],
        ImplicitExceptions: [])
        {
            RequiresGenericArguments = requiresGenericArguments,
        };

    private static TypeDefinitionModel Definition(
        int token,
        string name,
        params string[] genericParameters) => new(
        new EntityKey(Assembly, token),
        "Fixtures",
        name,
        IsValueType: false,
        [],
        [])
        {
            GenericArity = genericParameters.Length,
            GenericParameterNames = [.. genericParameters],
        };
}
