// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using Xunit;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class TypeTestRunPlannerTests
{
    private static readonly AssemblyIdentity Assembly = new("Tests");
    private static readonly CliTypeIdentity Target = Named("Target");

    // Consecutive ids are one run, whatever order the types come in, and a type listed twice counts once.
    [Fact]
    public void ConsecutiveIdsAreOneRun() =>
        Assert.Equal([(4, 6), (8, 8), (11, 11)], Runs(new([]), 11, 6, 4, 8, 5, 6).Matching);

    // From the target's id through its last subtype's all are its subtypes: one run where a matching type is among them.
    // Ids outside keep runs of their own, joined to it where they follow it or it follows them.
    [Theory]
    [InlineData(new[] { 21, 24 }, new[] { 20, 25 })]
    [InlineData(new[] { 19, 20, 26, 30 }, new[] { 19, 26, 30, 30 })]
    [InlineData(new[] { 10, 22, 27 }, new[] { 10, 10, 20, 25, 27, 27 })]
    // No matching type is among them, so none of them can be an object's.
    [InlineData(new[] { 10, 30 }, new[] { 10, 10, 30, 30 })]
    [InlineData(new int[0], new int[0])]
    public void TheTargetsSubtypesAreOneRun(int[] matching, int[] runs) => Assert.Equal(
        runs.Chunk(2).Select(run => (run[0], run[1])), Runs(new(new() { [Target] = (20, 25) }), matching).Matching);

    // A target that no type derives from has none, and its interval is empty.
    [Fact]
    public void ATargetWithoutASubtypeNumberHasNoInterval() =>
        Assert.Equal([(20, 21)], Runs(new(new() { [Target] = (20, 0) }), 20, 21).Matching);

    // A nullable value is boxed as the type below it, so its test's interval is that type's.
    [Fact]
    public void ANullablesIntervalIsItsValuesTypes()
    {
        var value = CliTypeIdentity.Named(Assembly, "Tests", "Value", isValueType: true);
        var nullable = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(new("System.Runtime"), "System", "Nullable`1", true), [value]);

        Assert.Equal([(20, 22)], Runs(new(new() { [value] = (20, 22) }), nullable, [21], []).Matching);
    }

    // The runtime checks a shared array's element, unless it is among the target's subtypes.
    [Fact]
    public void SharedArraysOutsideTheIntervalAreApart()
    {
        var runs = Runs(new(new() { [Target] = (20, 25) }), Target, [21, 31], [15, 23, 32]);

        Assert.Equal([(20, 25), (31, 31)], runs.Matching);
        Assert.Equal([15, 32], runs.Shared);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var layouts = new Layouts([]);
        var types = new NullableTypeResolver();
        var finder = new TypeRunFinder(new ProgramNumberOrderer());

        Assert.Equal("typeLayouts", Assert.Throws<ArgumentNullException>(() => new TypeTestRunPlanner(null!, types, finder)).ParamName);
        Assert.Equal("nullableTypes", Assert.Throws<ArgumentNullException>(() => new TypeTestRunPlanner(layouts, null!, finder)).ParamName);
        Assert.Equal("numbers", Assert.Throws<ArgumentNullException>(() => new TypeRunFinder(null!)).ParamName);
        Assert.Equal("finder", Assert.Throws<ArgumentNullException>(() => new TypeTestRunPlanner(layouts, types, null!)).ParamName);
        Assert.Throws<ArgumentNullException>(() => new TypeTestRunPlanner(layouts, types, finder).Plan(null!));
    }

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Tests", name, isValueType: false);

    private static ((int, int)[] Matching, int[] Shared) Runs(Layouts layouts, params int[] matching) => Runs(layouts, Target, matching, []);

    // The matching types by their ids, and those that are shared arrays.
    private static ((int, int)[] Matching, int[] Shared) Runs(Layouts layouts, CliTypeIdentity target, int[] matching, int[] shared)
    {
        var element = CliTypeIdentity.Named(Assembly, "System", "SharedArrayElement", false);
        CliTypeIdentity[] arrays = [.. shared.Select((_, index) => CliTypeIdentity.Array(element, index + 2))];
        for (var index = 0; index < shared.Length; index++) layouts.Types[arrays[index]] = (shared[index], 0);
        foreach (var id in matching) layouts.Types[Named($"T{id}")] = (id, 0);

        var runs = new TypeTestRunPlanner(layouts, new NullableTypeResolver(), new TypeRunFinder(new ProgramNumberOrderer()))
            .Plan(new("caller", 0, target, [.. arrays, .. matching.Select(id => Named($"T{id}"))]));

        Assert.All(runs.Matching, run => Assert.Equal(run.First.Value == run.Last.Value, run.IsOneType));
        return ([.. runs.Matching.Select(run => (run.First.Value, run.Last.Value))], [.. runs.Shared.Select(id => id.Value)]);
    }

    private sealed class Layouts(Dictionary<CliTypeIdentity, (int Id, int Last)> types) : ITypeLayoutProvider
    {
        public Dictionary<CliTypeIdentity, (int Id, int Last)> Types { get; } = types;

        public ProgramNumber StringTypeId => throw new NotSupportedException();

        public ProgramNumber TypeTypeId => throw new NotSupportedException();

        public ObjectLayout GetObjectLayout(CliTypeIdentity type) =>
            new(Types[type].Id, 16, []) { LastSubtypeId = Numbers.LastSubtype(Types[type].Last) };

        public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout)
        {
            var found = Types.ContainsKey(type);
            layout = found ? GetObjectLayout(type) : default;
            return found;
        }

        public ObjectLayout GetObjectLayout(EntityKey type) => throw new NotSupportedException();
    }
}
