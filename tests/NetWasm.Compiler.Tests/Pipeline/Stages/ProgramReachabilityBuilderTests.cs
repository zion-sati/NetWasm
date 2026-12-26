// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Splitting;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class ProgramReachabilityBuilderTests
{
    private static readonly ReachableProgram Program = ValidationTestData.Program();
    private static readonly ProgramFactAnswers Answers = new(false, true, true, []);

    private readonly StageCapabilities _capabilities = new();

    // The bodies the analysis reads fail on missing members first, then have a piece's bodies stubbed; the program
    // keeps the answers its facts were recorded with.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAnalysisReadsTheWrappedBodiesAndKeepsItsFacts(bool splits)
    {
        var read = _capabilities.Of<IMethodBodyReader>();
        var checkedBodies = _capabilities.Of<IMethodBodyReader>();
        var stubbed = _capabilities.Of<IMethodBodyReader>();
        var stubs = splits
            ? new CodeSplittingStubs(new HashSet<EntityKey>(), Program.MethodInstances.Values.Single()) { HeldFacts = Answers }
            : null;
        var preparation = Preparation();

        var reached = Builder(read, checkedBodies, stubbed).Reach(EmissionFixtures.Snapshot, preparation, stubs);

        Assert.Equal([EmissionFixtures.Snapshot, new RuntimeAsyncLowering(true, false)], _capabilities.ArgumentsOf<IMethodBodyReaderFactory>());
        Assert.Equal([read, true], _capabilities.ArgumentsOf<IMissingMemberBodyReaderFactory>());
        Assert.Equal([checkedBodies, stubs], _capabilities.ArgumentsOf<IStubbingMethodBodyReaderFactory>());
        Assert.Equal([splits ? Answers : null], _capabilities.ArgumentsOf<IProgramFactRecorderFactory>());
        var analyzed = _capabilities.ArgumentsOf<IWholeProgramAnalyzerFactory>();
        Assert.Contains(stubbed, analyzed);
        Assert.DoesNotContain(read, analyzed);
        Assert.Contains(preparation.InliningExcludedMethods, analyzed);
        Assert.Contains(17, analyzed);
        Assert.Equal([preparation.Entry.EntryPoint, preparation.Exports, preparation.ReachabilityRoots],
            _capabilities.ArgumentsOf<IWholeProgramAnalyzer>());
        Assert.Same(Answers, reached.Program.Facts);
        Assert.Same(Program.EntryPoint, reached.Program.EntryPoint);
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

    private ProgramReachabilityBuilder Builder(IMethodBodyReader? read = null, IMethodBodyReader? checkedBodies = null,
        IMethodBodyReader? stubbed = null) => new(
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
        _capabilities.Of<IMissingMemberBodyReaderFactory>(checkedBodies ?? _capabilities.Of<IMethodBodyReader>()),
        _capabilities.Of<IStubbingMethodBodyReaderFactory>(stubbed ?? _capabilities.Of<IMethodBodyReader>()),
        _capabilities.Of<IProgramFactRecorderFactory>(_capabilities.Of<IProgramFactRecorder>(Answers)));

    private TFactory Creates<TFactory, TCreated>()
        where TFactory : class
        where TCreated : class => _capabilities.Of<TFactory>(_capabilities.Of<TCreated>());
}
