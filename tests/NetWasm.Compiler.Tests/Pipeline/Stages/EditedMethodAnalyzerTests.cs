// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Splitting;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

// Method 1 and 2 are ordinary; 3 is generic, 4 belongs to a generic type, 5 to an instantiation and 6 is an instance.
public sealed class EditedMethodAnalyzerTests
{
    private readonly StageCapabilities _capabilities = new();

    private readonly Methods _methods = new();

    [Fact]
    public void AnalyzesEachDefinitionThatHasItsOwnInstance()
    {
        CliTypeIdentity[] allocated = [CliTypeIdentity.Named(new("Program"), "", "Allocated", false)];

        var edited = Analyzer().Analyze([.. Enumerable.Range(1, 6).Select(static key => new WrittenMethod(SplittingFixtures.Key(key)))], Program(allocated));

        Assert.Equal(["Method1", "Method2"], edited.Methods.Select(method => method.Method.Definition.Name));
        Assert.Equal([.. Enumerable.Range(3, 4).Select(SplittingFixtures.Key)], edited.Unanalyzed);
        Assert.Same(_methods.Planned, edited.Sites);
        Assert.Equal(edited.Methods, _methods.PlannedMethods!);
        Assert.Same(allocated, _methods.PlannedTypes);
    }

    [Fact]
    public void AnInstantiationIsAnalyzedItself()
    {
        var generic = EditedMethodFixtures.Instantiation(0x06000003);

        var edited = Analyzer().Analyze([new(SplittingFixtures.Key(3), generic)], Program());

        Assert.Same(generic, Assert.Single(edited.Methods).Method);
        Assert.Empty(edited.Unanalyzed);
    }

    [Fact]
    public void KeepsWhatEachMethodAddsToTheProgram()
    {
        var program = Program();
        var edited = Analyzer().Analyze([new(SplittingFixtures.Key(1))], program);

        var contribution = Assert.Single(edited.Contributions);
        Assert.Equal(edited.Methods[0].Method.CanonicalName, contribution.Key);
        Assert.Equal(_methods.Contribution, contribution.Value);
        Assert.Same(program, _methods.Program);
        Assert.Same(_methods.Written, Assert.Single(edited.Written));
    }

    [Fact]
    public void NamesTheMethodsOnlyAFullCompileDecides()
    {
        _methods.Undecided = ["Method2"];

        var edited = Analyzer().Analyze([new(SplittingFixtures.Key(1)), new(SplittingFixtures.Key(2))], Program());

        Assert.Equal([edited.Methods[1].Method.CanonicalName], edited.Undecided);
        Assert.Empty(Analyzer().Analyze([new(SplittingFixtures.Key(1))], Program()).Undecided);
    }

    [Fact]
    public void NamesTheMethodsTheReductionsRewrote()
    {
        _methods.Reduced = "Method2";

        var edited = Analyzer().Analyze([new(SplittingFixtures.Key(1)), new(SplittingFixtures.Key(2))], Program());

        Assert.Equal([edited.Methods[1].Method.CanonicalName], edited.Reduced);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("written", () => Analyzer().Analyze(null!, Program()));
        Assert.Throws<ArgumentNullException>("program", () => Analyzer().Analyze([], null!));
        Assert.Throws<ArgumentNullException>("analyzer", () => new EditedMethodAnalyzer(null!, _methods, _methods, _methods));
        Assert.Throws<ArgumentNullException>("sites", () => new EditedMethodAnalyzer(_methods, null!, _methods, _methods));
        Assert.Throws<ArgumentNullException>("methods", () => new EditedMethodAnalyzer(_methods, _methods, null!, _methods));
        Assert.Throws<ArgumentNullException>("instances", () => new EditedMethodAnalyzer(_methods, _methods, _methods, null!));
    }

    [Fact]
    public void AFactoryMakesOneForACompile()
    {
        var factory = Factory();

        Assert.Equal("Method1", Assert.Single(factory.Create(SplittingFixtures.Metadata(), SplittingFixtures.Preparation, CompilationInputs.Empty)
            .Methods.Analyze([new(SplittingFixtures.Key(1))], Program()).Methods).Method.Definition.Name);
        Assert.Throws<ArgumentNullException>("metadata", () => factory.Create(null!, SplittingFixtures.Preparation, CompilationInputs.Empty));
        Assert.Throws<ArgumentNullException>("preparation", () => factory.Create(SplittingFixtures.Metadata(), null!, CompilationInputs.Empty));
        Assert.Throws<ArgumentNullException>("previous", () => factory.Create(SplittingFixtures.Metadata(), SplittingFixtures.Preparation, null!));
        var (analyses, methods, instances) = (StageFixtures.Silent<IStandaloneMethodAnalysisFactory>(), StageFixtures.Silent<IMethodRepositoryFactory>(), StageFixtures.Silent<IMethodInstanceResolverFactory>());
        Assert.Throws<ArgumentNullException>("analyses", () => new EditedMethodAnalyzerFactory(null!, methods, instances, new ProgramItemHasher()));
        Assert.Throws<ArgumentNullException>("methods", () => new EditedMethodAnalyzerFactory(analyses, null!, instances, new ProgramItemHasher()));
        Assert.Throws<ArgumentNullException>("instances", () => new EditedMethodAnalyzerFactory(analyses, methods, null!, new ProgramItemHasher()));
        Assert.Throws<ArgumentNullException>("hasher", () => new EditedMethodAnalyzerFactory(analyses, methods, instances, null!));
    }

    private static EditedProgram Program(params CliTypeIdentity[] allocated) => new(allocated, ImmutableDictionary<EntityKey, string>.Empty);

    private EditedMethodAnalyzer Analyzer() => new(_methods, _methods, _methods, _methods);

    private StandaloneMethodAnalysis Analysis() => new(_methods, _methods,
        _capabilities.Of<IMethodContributionFingerprinter>(), _capabilities.Of<IMethodContributionReader>(), _capabilities.Of<IReachableMethodAnalyzer>(),
        _capabilities.Of<IAnsweredDeclarationFinder>(), _capabilities.Of<ITypeSwitchBodyFolder>());

    private EditedMethodAnalyzerFactory Factory() => new(Analyses(), _capabilities.Of<IMethodRepositoryFactory>(_methods),
        _capabilities.Of<IMethodInstanceResolverFactory>(_methods), new ProgramItemHasher());

    private StandaloneMethodAnalysisFactory Analyses() => new(
        _capabilities.Of<IStandaloneMethodAnalyzerFactory>(Analysis()),
        _capabilities.Of<IRuntimeIntrinsicRegistryFactory>(), _capabilities.Of<ITypeRepositoryFactory>(),
        _capabilities.Of<IFieldRepositoryFactory>(), _capabilities.Of<IMethodRepositoryFactory>(_methods),
        _capabilities.Of<ITypeFinderFactory>(), _capabilities.Of<ITypeDefinitionResolverFactory>(),
        _capabilities.Of<ITypeIdentityResolverFactory>(), _capabilities.Of<IBaseTypeIdentityResolverFactory>(),
        _capabilities.Of<IImplementedInterfaceResolverFactory>(), _capabilities.Of<IMethodBodyReaderFactory>(),
        _capabilities.Of<IMethodInstanceResolverFactory>(_methods), _capabilities.Of<IMethodImplementationResolverFactory>(),
        _capabilities.Of<ISymbolFormatterFactory>());

    private sealed class Methods : IMethodRepository, IMethodInstanceResolver, ISettledMethodAnalyzer, IAnalyzedSitePlanner
    {
        public ManagedMethodBody Written { get; } = EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(0x06000009)).Body;

        public string[] Undecided { get; set; } = [];

        public string? Reduced { get; set; }

        public EditedProgram? Program { get; private set; }

        public AnalyzedSites Planned { get; } = new(
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add("site", null!),
            ImmutableDictionary<string, TypeTestSiteModel>.Empty);

        public InputFingerprint Contribution { get; } = new(3, 4);

        public IReadOnlyCollection<ReachableMethodAnalysis>? PlannedMethods { get; private set; }

        public IReadOnlyCollection<CliTypeIdentity>? PlannedTypes { get; private set; }

        public MethodDefinitionModel GetMethod(EntityKey key)
        {
            var row = key.MetadataToken & 0xFFFFFF;
            return SplittingFixtures.Method(row, $"Method{row}") with { GenericArity = row == 3 ? 1 : 0 };
        }

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
            int ilOffset, CliGenericContext? genericContext = null)
        {
            var method = GetMethod(new EntityKey(source, metadataToken));
            Assert.Equal((method.Name, 0), (methodDisplayName, ilOffset));
            var instance = SplittingFixtures.Instance(method);
            var argument = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
            return method.Name switch
            {
                "Method4" => instance with
                {
                    DeclaringType = CliTypeIdentity.GenericInstantiation(instance.DeclaringType,
                        [CliTypeIdentity.GenericParameter(false, 0)]),
                },
                "Method5" => instance with
                {
                    DeclaringType = CliTypeIdentity.GenericInstantiation(instance.DeclaringType, [argument]),
                },
                "Method6" => instance with { MethodArguments = [argument] },
                _ => instance,
            };
        }

        public SettledMethod Analyze(MethodInstanceModel method, EditedProgram program)
        {
            Program = program;
            return new(Written, EditedMethodFixtures.Analysis(method), Contribution) { IsUndecided = Undecided.Contains(method.Definition.Name), IsReduced = method.Definition.Name == Reduced };
        }

        public AnalyzedSites Plan(IReadOnlyCollection<ReachableMethodAnalysis> analyses,
            IReadOnlyCollection<CliTypeIdentity> allocatedTypes)
        {
            (PlannedMethods, PlannedTypes) = (analyses, allocatedTypes);
            return Planned;
        }
    }

    [Fact]
    public void AnAnalysisNeedsBothItsParts()
    {
        Assert.Throws<ArgumentNullException>("methods", () => new EditedMethodAnalysis(null!, StageFixtures.Silent<IAnsweredDeclarationFinder>()));
        Assert.Throws<ArgumentNullException>("answers", () => new EditedMethodAnalysis(StageFixtures.Silent<IEditedMethodAnalyzer>(), null!));
    }
}
