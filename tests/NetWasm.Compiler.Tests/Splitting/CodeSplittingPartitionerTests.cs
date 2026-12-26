// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Tests.Splitting;

public sealed class CodeSplittingPartitionerTests
{
    private static readonly MetadataCompilationSnapshot Metadata = SplittingFixtures.Metadata(
        SplittingFixtures.Method(1, "LoadAsync"), SplittingFixtures.Method(2, "PreloadAsync"),
        SplittingFixtures.Method(3, "LoadAsync"), SplittingFixtures.Method(4, "NotLoaded"),
        SplittingFixtures.Method(5, "Unknown"), SplittingFixtures.Method(6, "Main"));

    private static readonly CompilationPreparation Preparation = SplittingFixtures.Preparation;

    private readonly Stages _stages = new();

    [Fact]
    public void PlansThePiecesOfTheRootsTheSplitCallsName()
    {
        _stages.Roots = _stages.Roots.Add("piece", [SplittingFixtures.Key(6)]);
        var program = ValidationTestData.Program();

        var partition = Partitioner().Partition(Metadata, Preparation, program);

        Assert.Same(_stages.Planned, partition);
        Assert.Same(_stages.Roots, _stages.PlannedRoots);
        Assert.Same(_stages.FoundIn, _stages.PlannedIn);
        var api = _stages.FoundIn!;
        Assert.Equal(6, api.Methods.Count);
        Assert.Equal([SplittingFixtures.Key(1), SplittingFixtures.Key(3)], api.Loads.OrderBy(key => key.MetadataToken));
        Assert.Equal([1, 2, 3, 4, 5], api.Library.Select(key => key.MetadataToken & 0xFFFFFF).Order());
        Assert.Equal((SplittingFixtures.Key(4), SplittingFixtures.Key(5)), (api.NotLoaded, api.Unknown));
    }

    [Fact]
    public void AProgramWithoutSplitCallsHasNoPieces()
    {
        var partition = Partitioner().Partition(Metadata, Preparation, ValidationTestData.Program());

        Assert.Empty(partition.Pieces);
        Assert.Equal(SplittingFixtures.Key(4), partition.NotLoaded);
        Assert.Null(_stages.PlannedIn);
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var program = ValidationTestData.Program();

        Assert.Throws<ArgumentNullException>(() => Partitioner().Partition(null!, Preparation, program));
        Assert.Throws<ArgumentNullException>(() => Partitioner().Partition(Metadata, null!, program));
        Assert.Throws<ArgumentNullException>(() => Partitioner().Partition(Metadata, Preparation, null!));
    }

    private CodeSplittingPartitioner Partitioner() => new(new Library(), _stages, _stages);

    // Finds the roots it is given, and records what the planner is asked.
    private sealed class Stages : ICodeSplittingRootFinder, ICodeSplittingPlanner
    {
        public ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> Roots { get; set; } =
            ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>>.Empty;

        public CodeSplittingPartition Planned { get; } = new([], SplittingFixtures.Key(4));

        public CodeSplittingApi? FoundIn { get; private set; }

        public CodeSplittingApi? PlannedIn { get; private set; }

        public ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>>? PlannedRoots { get; private set; }

        public ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> Find(
            MetadataCompilationSnapshot metadata, ReachableProgram program, CodeSplittingApi api)
        {
            FoundIn = api;
            return Roots;
        }

        public CodeSplittingPartition Plan(MetadataCompilationSnapshot metadata, CompilationPreparation preparation,
            ReachableProgram program, CodeSplittingApi api, ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> roots)
        {
            PlannedIn = api;
            PlannedRoots = roots;
            return Planned;
        }
    }

    // The core library's two splitting types.
    private sealed class Library : ITypeFinderFactory, ITypeFinder
    {
        public ITypeFinder Create(MetadataCompilationSnapshot snapshot) => this;

        public TypeDefinitionModel FindType(string fullName, string feature) => fullName switch
        {
            "NetWasm.Splitting.LazyModule" => Type(2, "LazyModule", 1, 2, 3),
            "NetWasm.Splitting.LazyModuleHost" => Type(3, "LazyModuleHost", 4, 5),
            _ => throw new InvalidOperationException(fullName),
        };

        private static TypeDefinitionModel Type(int row, string name, params int[] methods) =>
            new(new EntityKey(SplittingFixtures.Assembly, 0x02000000 | row), "NetWasm.Splitting", name, false, [],
                [.. methods.Select(SplittingFixtures.Key)]);
    }
}
