// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class ProgramReachabilityBuilderTests
{
    private static readonly ReachableProgram Program = ValidationTestData.Program();

    private readonly StageCapabilities _capabilities = new();

    // The bodies the analysis reads fail on missing members first, and it starts from the bodies it is given.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAnalysisReadsTheCheckedBodiesAndStartsFromTheGivenOnes(bool settled)
    {
        var read = _capabilities.Of<IMethodBodyReader>();
        var checkedBodies = _capabilities.Of<IMethodBodyReader>();
        var starting = settled ? ImmutableDictionary<string, CilMethodBody>.Empty : null;
        var preparation = Preparation();

        var reached = Builder(read, checkedBodies).Reach(EmissionFixtures.Snapshot, preparation, starting);

        Assert.Equal([EmissionFixtures.Snapshot, new RuntimeAsyncLowering(true, false)], _capabilities.ArgumentsOf<IMethodBodyReaderFactory>());
        Assert.Equal([read, true], _capabilities.ArgumentsOf<IMissingMemberBodyReaderFactory>());
        var analyzed = _capabilities.ArgumentsOf<IWholeProgramAnalyzerFactory>();
        Assert.Contains(checkedBodies, analyzed);
        Assert.DoesNotContain(read, analyzed);
        Assert.Contains(preparation.InliningExcludedMethods, analyzed);
        Assert.Contains(17, analyzed);
        Assert.Equal([preparation.Entry.EntryPoint, preparation.Exports, preparation.ReachabilityRoots, starting],
            _capabilities.ArgumentsOf<IWholeProgramAnalyzer>());
        Assert.Same(Program, reached.Program);
    }

    // What the analysis read the program through is what its readers get.
    [Fact]
    public void TheServicesTheAnalysisUsedComeWithTheProgram()
    {
        var reached = Builder().Reach(EmissionFixtures.Snapshot, Preparation(), null);

        var analyzed = _capabilities.ArgumentsOf<IWholeProgramAnalyzerFactory>();
        foreach (object service in new object[]
        {
            reached.Types, reached.Fields, reached.Methods, reached.TypeDefinitions, reached.Identities, reached.MethodInstances,
            reached.Symbols, reached.RuntimeIntrinsics,
        })
        {
            Assert.Contains(analyzed, argument => ReferenceEquals(argument, service));
        }
        Assert.NotNull(reached.TypeClassifier);
    }

    [Fact]
    public void NeedsAProgramAndItsPreparation()
    {
        Assert.Throws<ArgumentNullException>(() => Builder().Reach(null!, Preparation(), null));
        Assert.Throws<ArgumentNullException>(() => Builder().Reach(EmissionFixtures.Snapshot, null!, null));
    }

    private static CompilationPreparation Preparation()
    {
        var prepared = EmissionFixtures.Preparation(Program,
            EmissionFixtures.Settings() with { RuntimeAsyncSuspension = RuntimeAsyncSuspensionPolicy.WholeProgram });
        return new(prepared.ComponentContract, prepared.Entry, prepared.Exports, prepared.ReachabilityRoots, null, null,
            prepared.OptimizationSettings, prepared.World)
        {
            MissingApiAsError = true,
            InliningExcludedMethods = [new(EmissionFixtures.App, 0x06000033)],
            ClosureOrderSeed = 17,
        };
    }

    private ProgramReachabilityBuilder Builder(IMethodBodyReader? read = null, IMethodBodyReader? checkedBodies = null) => new(
        _capabilities.Of<IWholeProgramAnalyzerFactory>(_capabilities.Of<IWholeProgramAnalyzer>(Program)),
        Creates<IRuntimeIntrinsicRegistryFactory, IRuntimeIntrinsicRegistry>(),
        Creates<ITypeRepositoryFactory, ITypeRepository>(),
        Creates<IFieldRepositoryFactory, IFieldRepository>(),
        Creates<IMethodRepositoryFactory, IMethodRepository>(),
        Creates<ITypeClassifierFactory, ITypeClassifier>(),
        Creates<ITypeFinderFactory, ITypeFinder>(),
        Creates<ITypeDefinitionResolverFactory, ITypeDefinitionResolver>(),
        Creates<ITypeIdentityResolverFactory, ITypeIdentityResolver>(),
        Creates<IBaseTypeIdentityResolverFactory, IBaseTypeIdentityResolver>(),
        Creates<IImplementedInterfaceResolverFactory, IImplementedInterfaceResolver>(),
        _capabilities.Of<IMethodBodyReaderFactory>(read ?? _capabilities.Of<IMethodBodyReader>()),
        Creates<IMethodInstanceResolverFactory, IMethodInstanceResolver>(),
        Creates<IMethodImplementationResolverFactory, IMethodImplementationResolver>(),
        Creates<ISymbolFormatterFactory, ISymbolFormatter>(),
        Creates<IJavaScriptAsyncBindingResolverFactory, IJavaScriptAsyncBindingResolver>(),
        _capabilities.Of<IMissingMemberBodyReaderFactory>(checkedBodies ?? _capabilities.Of<IMethodBodyReader>()));

    private TFactory Creates<TFactory, TCreated>()
        where TFactory : class
        where TCreated : class => _capabilities.Of<TFactory>(_capabilities.Of<TCreated>());
}
