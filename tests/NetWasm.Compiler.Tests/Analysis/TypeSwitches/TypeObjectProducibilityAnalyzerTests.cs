// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class TypeObjectProducibilityAnalyzerTests
{
    [Fact]
    public void AProgramThatScansTheTypeTableCanMakeEveryType() =>
        Assert.Null(Analyzer(new Planner([]), new FixedScans(null)).Producible(ProgramOf()));

    // A lookup of an instantiation of Box<> makes every instantiation of it and of the definitions its facts name, and the
    // other types they name, with those types' own facts.
    [Fact]
    public void ALookedUpDefinitionsInstantiationsAndTheirFactsCanBeMade()
    {
        var (box, other, unseen) = (Named("Box`1"), Named("Other`1"), Named("Unseen`1"));
        CliTypeIdentity Of(CliTypeIdentity definition) => CliTypeIdentity.GenericInstantiation(definition, [Named("Allocated")]);
        var planner = new Planner([Named("Base")]);

        var producible = Analyzer(planner, new FixedScans([box])).Producible(ProgramOf())!;

        Assert.Equal([Named("Runtime")], planner.Seeds);
        Assert.Equal(["Base", "Runtime"], Names(producible));
        Assert.True(producible.Contains(Of(box)));
        Assert.True(producible.Contains(Of(other)));
        Assert.False(producible.Contains(Of(unseen)));
        Assert.False(producible.Contains(CliTypeIdentity.SzArray(Of(box))));
        Assert.False(producible.Contains(Named("Allocated")));
    }

    [Fact]
    public void RunTimeAllocatedUninitializedAndMarshalledTypesAndTheirPlannedFactsCanBeMade()
    {
        var planner = new Planner([Named("Base")]);
        var program = ProgramOf(Managed(Method("Fixture.Other", "FindByName", 2), Body(Instruction(0, CilOperation.Return)))) with
        {
            RuntimeTypes = [Named("Runtime"), Named("Tested")],
            TypeObjects = [Named("Runtime")],
            AllocatedTypes = [Named("Allocated")],
            UninitializedObjectTypes = [Named("Uninitialized")],
            StructMarshallingTypes = [Named("Marshalled")],
            RequiresGenericArguments = true,
            RequiresInterfaces = true,
        };

        var producible = Analyzer(planner).Producible(program);

        Assert.Equal(
            ["Base", "Runtime", "Allocated", "Uninitialized", "Marshalled"],
            Names(producible!));
        Assert.Equal(new RuntimeTypeFactReads(GenericArguments: true, Interfaces: true), planner.Reads);
        Assert.Equal(4, planner.Seeds.Length);
    }

    [Fact]
    public void TheElementsOfTheProgramsArraysCanBeMade()
    {
        var program = ProgramOf() with
        {
            TypeObjects = [CliTypeIdentity.SzArray(Named("RuntimeElement"))],
            AllocatedTypes = [CliTypeIdentity.Array(Named("AllocatedElement"), 2)],
            ConstructedTypes = [CliTypeIdentity.SzArray(Named("ConstructedElement")), Named("NotAnArray")],
        };

        Assert.Equal(["RuntimeElement", "AllocatedElement", "ConstructedElement"],
            Names(Analyzer(new Planner([])).Producible(program)!));
    }

    [Fact]
    public void RejectsMissingDependenciesAndProgram()
    {
        var (scans, constructions) = (new FixedScans([]), new Constructions());
        Assert.Throws<ArgumentNullException>(() => new TypeObjectProducibilityAnalyzer(null!, scans, constructions));
        Assert.Throws<ArgumentNullException>(() => new TypeObjectProducibilityAnalyzer(new Planner([]), null!, constructions));
        Assert.Throws<ArgumentNullException>(() => new TypeObjectProducibilityAnalyzer(new Planner([]), scans, null!));
        Assert.Throws<ArgumentNullException>(() => new ProducibleTypeObjects(null!, []));
        Assert.Throws<ArgumentNullException>(() => new ProducibleTypeObjects([], null!));
        Assert.Throws<ArgumentNullException>(() => new ProducibleTypeObjects([], []).Contains(null!));
        Assert.Throws<ArgumentNullException>(() => Analyzer(new Planner([])).Producible(null!));
    }

    // The short names of the producible types, by their canonical names.
    private static readonly string[] s_names =
        ["Base", "Runtime", "Allocated", "Uninitialized", "Marshalled", "RuntimeElement", "AllocatedElement", "ConstructedElement",
            "NotAnArray"];

    private static string[] Names(ProducibleTypeObjects producible) =>
        [.. s_names.Where(name => producible.Contains(Named(name)))];

    private static TypeObjectProducibilityAnalyzer Analyzer(Planner planner, FixedScans? scans = null) =>
        new(planner, scans ?? new FixedScans([]), new Constructions());

    private sealed class FixedScans(ImmutableArray<CliTypeIdentity>? definitions) : ITypeTableScanReader
    {
        public ImmutableArray<CliTypeIdentity>? Read(ReachableProgram program) => definitions;
    }

    private sealed class Constructions : IConstructionFactsReader
    {
        public ConstructionFacts Read(CliTypeIdentity definition) => new([definition, Named("Other`1")], [Named("Runtime")]);
    }

    private sealed class Planner(ImmutableArray<CliTypeIdentity> planned) : IRuntimeTypeFactsClosurePlanner
    {
        public RuntimeTypeFactReads Reads { get; private set; }

        public ImmutableArray<CliTypeIdentity> Seeds { get; private set; } = [];

        public ImmutableArray<CliTypeIdentity> Plan(ImmutableArray<CliTypeIdentity> seeds, RuntimeTypeFactReads reads)
        {
            Seeds = seeds;
            Reads = reads;
            return planned;
        }

        public ImmutableArray<CliTypeIdentity> Plan(ImmutableArray<CliTypeIdentity> seeds, RuntimeTypeFactsClosure known) =>
            throw new NotSupportedException();
    }
}
