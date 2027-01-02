// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.Analysis.ReturnedArguments;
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

    private static readonly UnsettledProgramException Unsettled =
        new(new(DiagnosticCode.CompilerInvariant, "The compiler left out code of Take."), []);

    private static readonly CliTypeIdentity Color = CliTypeIdentity.Named(new("Library"), "", "Color", isValueType: true);

    private readonly StageCapabilities _capabilities = new();
    private readonly RecordingAnalysisSteps _steps = new();
    private readonly List<ReachabilityRoots> _roots = [];

    // The bodies the analysis reads fail on missing members first, and it starts from the bodies it is given.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAnalysisReadsTheCheckedBodiesAndStartsFromTheGivenOnes(bool settled)
    {
        var read = _capabilities.Of<IMethodBodyReader>();
        var checkedBodies = _capabilities.Of<IMethodBodyReader>();
        var complete = _capabilities.Of<IMethodBodyReader>();
        var starting = settled ? ImmutableDictionary<string, CilMethodBody>.Empty : null;
        var preparation = Preparation();

        var reached = Builder(read, checkedBodies, complete).Reach(EmissionFixtures.Snapshot, preparation, starting);

        Assert.Equal([EmissionFixtures.Snapshot, new RuntimeAsyncLowering(true, false)], _capabilities.ArgumentsOf<IMethodBodyReaderFactory>());
        Assert.Equal([read, true], _capabilities.ArgumentsOf<IMissingMemberBodyReaderFactory>());
        var analyzed = _capabilities.ArgumentsOf<IWholeProgramAnalyzerFactory>();
        Assert.Same(checkedBodies, _capabilities.ArgumentsOf<IReturnedArgumentBodyReaderFactory>()[0]);
        Assert.Contains(complete, analyzed);
        Assert.DoesNotContain(read, analyzed);
        Assert.DoesNotContain(checkedBodies, analyzed);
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

    // A program an analysis cannot settle is analyzed again with no code left out, and that program is the one compiled.
    [Fact]
    public void AProgramThatIsNotSettledIsAnalyzedAgainWithNoCodeLeftOut()
    {
        var preparation = Preparation(UntakenBranchEliminationPolicy.WholeProgram);

        Assert.Same(Program, Builder(new Analyzer(_roots, Unsettled, null)).Reach(EmissionFixtures.Snapshot, preparation, null).Program);

        Assert.Equal([preparation.OptimizationSettings,
            preparation.OptimizationSettings with { UntakenBranchElimination = UntakenBranchEliminationPolicy.Disabled }], AnalyzedWith());
        Assert.Equal(["analysis with no code left out (The compiler left out code of Take.)"], _steps.Steps);
    }

    // A type the analysis learned of too late is a root of the next one, beside the roots there are, also where the compile
    // verifies itself.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AProgramThatMakesATypeAfterAllIsAnalyzedAgainKnowingIt(bool verifies)
    {
        var late = new UnsettledProgramException(new(DiagnosticCode.CompilerInvariant, "A comparison with Color was folded."), [Color]);
        var preparation = Preparation(UntakenBranchEliminationPolicy.WholeProgram, verifies);

        Assert.Same(Program, Builder(new Analyzer(_roots, late, null)).Reach(EmissionFixtures.Snapshot, preparation, null).Program);

        Assert.Equal([preparation.OptimizationSettings, preparation.OptimizationSettings], AnalyzedWith());
        Assert.Equal(2, _roots.Count);
        Assert.Same(preparation.ReachabilityRoots, _roots[0]);
        Assert.Equal([.. preparation.ReachabilityRoots.RuntimeTypes, Color], _roots[1].RuntimeTypes);
        Assert.Equal(preparation.ReachabilityRoots.Methods, _roots[1].Methods);
        Assert.Equal(["analysis that knows [Library]Color (A comparison with Color was folded.)"], _steps.Steps);
    }

    // A compile that verifies itself shows what the analysis could not follow, one that leaves out no code has nothing to put
    // back, and what the second analysis finds is not the left out code's doing.
    [Theory]
    [InlineData(true, UntakenBranchEliminationPolicy.WholeProgram, 1)]
    [InlineData(false, UntakenBranchEliminationPolicy.Disabled, 1)]
    [InlineData(false, UntakenBranchEliminationPolicy.WholeProgram, 2)]
    public void AProgramThatStaysUnsettledFailsTheCompile(bool verifies, UntakenBranchEliminationPolicy policy, int analyses)
    {
        var builder = Builder(new Analyzer(_roots, Unsettled, Unsettled));

        var failure = Assert.Throws<CompilerException>(() => builder.Reach(EmissionFixtures.Snapshot, Preparation(policy, verifies), null));

        Assert.Equal(Unsettled.Diagnostic, failure.Diagnostic);
        Assert.Same(Unsettled, failure.InnerException);
        Assert.Equal(analyses, AnalyzedWith().Count());
    }

    [Fact]
    public void NeedsAProgramAndItsPreparation()
    {
        Assert.Throws<ArgumentNullException>(() => Builder().Reach(null!, Preparation(), null));
        Assert.Throws<ArgumentNullException>(() => Builder().Reach(EmissionFixtures.Snapshot, null!, null));
    }

    private IEnumerable<WasmOptimizationSettings> AnalyzedWith() => _capabilities.Calls
        .Where(static call => call.Capability == typeof(IWholeProgramAnalyzerFactory))
        .Select(static call => call.Arguments.OfType<WasmOptimizationSettings>().Single());

    private static CompilationPreparation Preparation(
        UntakenBranchEliminationPolicy untakenBranches = UntakenBranchEliminationPolicy.Disabled, bool verifies = false)
    {
        var prepared = EmissionFixtures.Preparation(Program,
            EmissionFixtures.Settings() with { RuntimeAsyncSuspension = RuntimeAsyncSuspensionPolicy.WholeProgram, UntakenBranchElimination = untakenBranches });
        return new(prepared.ComponentContract, prepared.Entry, prepared.Exports, prepared.ReachabilityRoots, null, null,
            prepared.OptimizationSettings, prepared.World)
        {
            MissingApiAsError = true,
            InliningExcludedMethods = [new(EmissionFixtures.App, 0x06000033)],
            ClosureOrderSeed = 17,
            VerifiesRoundReuse = verifies,
        };
    }

    private ProgramReachabilityBuilder Builder(IMethodBodyReader? read = null, IMethodBodyReader? checkedBodies = null, IMethodBodyReader? complete = null) =>
        Builder(_capabilities.Of<IWholeProgramAnalyzer>(Program), read, checkedBodies, complete);

    private ProgramReachabilityBuilder Builder(IWholeProgramAnalyzer analyzer, IMethodBodyReader? read = null,
        IMethodBodyReader? checkedBodies = null, IMethodBodyReader? complete = null) => new(
        _capabilities.Of<IWholeProgramAnalyzerFactory>(analyzer),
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
        _capabilities.Of<IReturnedArgumentBodyReaderFactory>(complete ?? _capabilities.Of<IMethodBodyReader>()),
        new RepeatedAnalysisPlanner(),
        _steps);

    private TFactory Creates<TFactory, TCreated>()
        where TFactory : class
        where TCreated : class => _capabilities.Of<TFactory>(_capabilities.Of<TCreated>());

    // Fails each analysis with its failure, or gives the program for none.
    private sealed class Analyzer(List<ReachabilityRoots> given, params UnsettledProgramException?[] failures) : IWholeProgramAnalyzer
    {
        private int _analyses;

        public ReachableProgram Analyze(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
            ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? startingBodies = null)
        {
            given.Add(roots!);
            return failures[_analyses++] is { } failure ? throw failure : Program;
        }
    }
}
