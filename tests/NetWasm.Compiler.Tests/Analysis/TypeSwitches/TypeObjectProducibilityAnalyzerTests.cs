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
    [Theory]
    [InlineData("System.Type", "FindByName", false)]
    [InlineData("System.Reflection.RuntimeAssembly", "Types", true)]
    public void AProgramThatScansTheTypeTableCanMakeEveryType(string type, string name, bool constructed)
    {
        var scan = Managed(Method(type, name, 1), Body(Instruction(0, CilOperation.Return)));
        var program = constructed
            ? ProgramOf() with { ConstructedMethods = ImmutableDictionary<string, NetWasm.Compiler.ControlFlow.ManagedMethodBody>.Empty.Add(scan.Method.CanonicalName, scan).ToProgramDictionary() }
            : ProgramOf(scan);

        Assert.Null(new TypeObjectProducibilityAnalyzer(new Planner([])).Producible(program));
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

        var producible = new TypeObjectProducibilityAnalyzer(planner).Producible(program);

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
            Names(new TypeObjectProducibilityAnalyzer(new Planner([])).Producible(program)!));
    }

    [Fact]
    public void RejectsMissingDependenciesAndProgram()
    {
        Assert.Throws<ArgumentNullException>(() => new TypeObjectProducibilityAnalyzer(null!));
        Assert.Throws<ArgumentNullException>(() => new TypeObjectProducibilityAnalyzer(new Planner([])).Producible(null!));
    }

    // The short names of the producible types, by their canonical names.
    private static readonly string[] s_names =
        ["Base", "Runtime", "Allocated", "Uninitialized", "Marshalled", "RuntimeElement", "AllocatedElement", "ConstructedElement",
            "NotAnArray"];

    private static string[] Names(ImmutableHashSet<string> producible) =>
        [.. s_names.Where(name => producible.Contains(Named(name).CanonicalName))];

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
