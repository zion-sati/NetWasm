// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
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

        var edited = Analyzer().Analyze(SplittingFixtures.Metadata(), SplittingFixtures.Preparation,
            [.. Enumerable.Range(1, 6).Select(SplittingFixtures.Key)], allocated);

        Assert.Equal(["Method1", "Method2"], edited.Methods.Select(method => method.Method.Definition.Name));
        Assert.Equal([.. Enumerable.Range(3, 4).Select(SplittingFixtures.Key)], edited.Unanalyzed);
        Assert.Same(_methods.Planned, edited.Sites);
        Assert.Equal(edited.Methods, _methods.PlannedMethods!);
        Assert.Same(allocated, _methods.PlannedTypes);
    }

    // The flow fingerprint reads which of the method's calls the plan dispatches.
    [Fact]
    public void FingerprintsEachMethodAgainstItsPlannedCalls()
    {
        var edited = Analyzer().Analyze(SplittingFixtures.Metadata(), SplittingFixtures.Preparation,
            [SplittingFixtures.Key(1)], []);

        var fingerprint = Assert.Single(edited.FlowFingerprints);
        Assert.Equal(edited.Methods[0].Method.CanonicalName, fingerprint.Key);
        Assert.Equal(_methods.Flow, fingerprint.Value);
        Assert.Equal((true, false), _methods.Sites);
    }

    [Fact]
    public void NeedsMetadataPreparationAndDefinitions()
    {
        var analyzer = Analyzer();

        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(null!, SplittingFixtures.Preparation, [], []));
        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(SplittingFixtures.Metadata(), null!, [], []));
        Assert.Throws<ArgumentNullException>(() =>
            analyzer.Analyze(SplittingFixtures.Metadata(), SplittingFixtures.Preparation, null!, []));
    }

    private EditedMethodAnalyzer Analyzer() => new(
        _capabilities.Of<IStandaloneMethodAnalyzerFactory>(new StandaloneMethodAnalysis(_methods, _methods, _methods)),
        _capabilities.Of<IRuntimeIntrinsicRegistryFactory>(), _capabilities.Of<ITypeRepositoryFactory>(),
        _capabilities.Of<IFieldRepositoryFactory>(), _capabilities.Of<IMethodRepositoryFactory>(_methods),
        _capabilities.Of<ITypeFinderFactory>(), _capabilities.Of<ITypeDefinitionResolverFactory>(),
        _capabilities.Of<ITypeIdentityResolverFactory>(), _capabilities.Of<IBaseTypeIdentityResolverFactory>(),
        _capabilities.Of<IImplementedInterfaceResolverFactory>(), _capabilities.Of<IMethodBodyReaderFactory>(),
        _capabilities.Of<IMethodInstanceResolverFactory>(_methods), _capabilities.Of<IMethodImplementationResolverFactory>(),
        _capabilities.Of<ISymbolFormatterFactory>());

    private sealed class Methods : IMethodRepository, IMethodInstanceResolver, IReachableMethodAnalyzer, IAnalyzedSitePlanner,
        IReceiverFlowFingerprinter
    {
        public AnalyzedSites Planned { get; } = new(
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add("site", null!),
            ImmutableDictionary<string, TypeTestSiteModel>.Empty);

        public InputFingerprint Flow { get; } = new(3, 4);

        public IReadOnlyCollection<ReachableMethodAnalysis>? PlannedMethods { get; private set; }

        public IReadOnlyCollection<CliTypeIdentity>? PlannedTypes { get; private set; }

        public (bool Planned, bool Other) Sites { get; private set; }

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

        public ReachableMethodAnalysis Analyze(ReachableMethodRequest request) => new(request.Method,
            ValidationTestData.ManagedMethodBody([new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())],
                request.Method.Definition, request.Method),
            [], [], new([], [], [], [], [], [], [], [], [], [], []))
        {
            ReachableRegions = [],
        };

        public AnalyzedSites Plan(IReadOnlyCollection<ReachableMethodAnalysis> analyses,
            IReadOnlyCollection<CliTypeIdentity> allocatedTypes)
        {
            (PlannedMethods, PlannedTypes) = (analyses, allocatedTypes);
            return Planned;
        }

        public InputFingerprint Fingerprint(ManagedMethodBody body, Func<string, bool> isDispatchSite)
        {
            Sites = (isDispatchSite("site"), isDispatchSite("other"));
            return Flow;
        }
    }
}
