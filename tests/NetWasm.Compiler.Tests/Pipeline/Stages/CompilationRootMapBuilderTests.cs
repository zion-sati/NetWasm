// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Validation;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationRootMapBuilderTests
{
    private readonly StageCapabilities _capabilities = new();
    private readonly List<RootMapAnalysisRequest> _analyzed = [];
    private readonly List<int> _workers = [];

    // One worker analyzes on the compile's own layouts; more, or a compile that keeps units, on forks that are
    // published once the maps are valid.
    [Theory]
    [InlineData(1, false, 0)]
    [InlineData(4, false, 2)]
    [InlineData(1, true, 1)]
    public void EveryBodyGetsTheMapOfItsOwnAnalysis(int workers, bool keepsUnits, int forks)
    {
        var program = Program();
        using var units = keepsUnits ? new CompiledUnitState(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))) : null;

        var mapped = Builder(workers).Analyze(EmissionFixtures.Snapshot, StageFixtures.Layouts, program, IdleTargetPolicy.OneCollectingTarget, units);

        Assert.Equal(program.Methods.Keys, mapped.RootMaps.Keys);
        Assert.Equal(program.ConstructedMethods.Keys, mapped.ConstructedRootMaps.Keys);
        Assert.Equal(Slots(program.Methods.Values.Single()), mapped.RootMaps.Values.Single().SlotCount);
        Assert.Equal(Slots(program.ConstructedMethods.Values.Single()), mapped.ConstructedRootMaps.Values.Single().SlotCount);
        Assert.All(_analyzed, request =>
        {
            Assert.True(request.AllocatingMethods.Contains(Collecting));
            Assert.True(request.AllocatingConstructedMethods.Contains("collects"));
        });
        Assert.Equal(forks == 0 ? [] : [forks], _workers);
        Assert.Equal(forks == 0 ? 0 : 1, _capabilities.Calls.Count(call => call.Capability == typeof(IManagedLayoutForkPublisher)));
        var validated = _capabilities.ArgumentsOf<IRootMapInvariantValidator>();
        Assert.Same(mapped, validated[3]);
        Assert.Null(validated[5]);
    }

    // Maps taken from units are named to the validator, which knows they were checked when they were kept.
    [Fact]
    public void MapsTakenFromUnitsAreNamedToTheValidator()
    {
        using var units = new CompiledUnitState(null);
        units.RootMapSources["restored"] = default;

        Builder(2).Analyze(EmissionFixtures.Snapshot, StageFixtures.Layouts, Program(), IdleTargetPolicy.OneCollectingTarget, units);

        Assert.Equal("restored", Assert.Single(Assert.IsAssignableFrom<IReadOnlySet<string>>(_capabilities.ArgumentsOf<IRootMapInvariantValidator>()[5])));
    }

    // A program without bodies still has one fork to create.
    [Fact]
    public void AProgramWithoutBodiesHasNoMaps()
    {
        var program = Program() with
        {
            Methods = ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.ToProgramDictionary(),
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.ToProgramDictionary(),
        };

        var mapped = Builder(4).Analyze(EmissionFixtures.Snapshot, StageFixtures.Layouts, program, IdleTargetPolicy.OneCollectingTarget);

        Assert.Empty(mapped.RootMaps);
        Assert.Equal([1], _workers);
    }

    [Fact]
    public void NeedsAProgramAndItsLayouts()
    {
        var builder = Builder(1);
        Assert.Throws<ArgumentNullException>(() => builder.Analyze(null!, StageFixtures.Layouts, Program(), IdleTargetPolicy.OneCollectingTarget));
        Assert.Throws<ArgumentNullException>(() => builder.Analyze(EmissionFixtures.Snapshot, null!, Program(), IdleTargetPolicy.OneCollectingTarget));
        Assert.Throws<ArgumentNullException>(() => builder.Analyze(EmissionFixtures.Snapshot, StageFixtures.Layouts, null!, IdleTargetPolicy.OneCollectingTarget));
    }

    private static EntityKey Collecting { get; } = new(ValidationTestData.Assembly, 0x06000077);

    // A method, and a constructed one with another body.
    private static ReachableProgram Program()
    {
        var constructed = ValidationTestData.ManagedMethodBody(
        [
            new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None()),
            new CilInstruction(1, 1, CilOperation.Return, new CilOperand.None()),
        ]);
        return ValidationTestData.Program() with
        {
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.Add("constructed", constructed).ToProgramDictionary(),
            ReturnsAfterCollectingMethods = [Collecting],
            ConstructedReturnsAfterCollectingMethods = ["collects"],
        };
    }

    private static int Slots(ManagedMethodBody body) => body.ControlFlow.Graph.MethodBody.Instructions.Length;

    private CompilationRootMapBuilder Builder(int workers) => new(
        _capabilities.Of<IRootMapAnalyzerFactory>(EmissionFixtures.Fake<IRootMapAnalyzer>((_, arguments) =>
        {
            var request = (RootMapAnalysisRequest)arguments[0]!;
            _analyzed.Add(request);
            // As many slots as the body has instructions, so a map tells whose it is.
            return new MethodRootMap(request.Method.Method.Definition.Key, Enumerable.Range(0, Slots(request.Method))
                .ToImmutableDictionary(index => new RootSource(RootSourceKind.Local, index), index => index), []);
        })),
        _capabilities.Of<IRootMapInvariantValidator>(),
        _capabilities.Of<ITypeRepositoryFactory>(ValidationTestData.Types()),
        _capabilities.Of<IFieldRepositoryFactory>(ValidationTestData.Fields()),
        _capabilities.Of<IMethodRepositoryFactory>(ValidationTestData.Methods()),
        _capabilities.Of<ITypeDefinitionResolverFactory>(_capabilities.Of<ITypeDefinitionResolver>()),
        _capabilities.Of<IValueLayoutResolverFactory>(_capabilities.Of<IValueLayoutResolver>()),
        _capabilities.Of<IValueLayoutProviderFactory>(_capabilities.Of<IValueLayoutProvider>()),
        _capabilities.Of<IManagedLayoutForkSourceFactory>(EmissionFixtures.Fake<IManagedLayoutForkSource>((_, arguments) =>
        {
            var count = (int)arguments[0]!;
            _workers.Add(count);
            return new ManagedLayoutForks([.. Enumerable.Range(0, count).Select(_ => new ManagedLayoutFork(
                _capabilities.Of<IValueLayoutProvider>(), _capabilities.Of<IInstanceFieldLayoutProvider>()))],
                _capabilities.Of<IManagedLayoutForkPublisher>());
        })),
        new InOrder(),
        new CompilerParallelism(workers),
        _capabilities.Of<ITypeClassifierFactory>(ValidationTestData.TypeClassifier()),
        _capabilities.Of<IUnitTypeResolverFactory>(_capabilities.Of<IUnitTypeResolver>()));

    // Gives the requests to the workers in turn.
    private sealed class InOrder : IIndexedWorkExecutor
    {
        public TResult[] Execute<TWorker, TResult>(IReadOnlyList<TWorker> workers, int requestCount, Func<TWorker, int, TResult> work) =>
            [.. Enumerable.Range(0, requestCount).Select(index => work(workers[index % workers.Count], index))];
    }
}
