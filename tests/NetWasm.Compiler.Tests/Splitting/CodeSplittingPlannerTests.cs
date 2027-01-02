// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Splitting;
using NetWasm.Extensions.Logging;
using NetWasm.Extensions.Logging.Abstractions;

namespace NetWasm.Compiler.Tests.Splitting;

// The program reaches methods 1 to 9: NotLoaded is 1, Unknown 2, and lambda n of piece p is given by each test.
public sealed class CodeSplittingPlannerTests
{
    private const int NotLoaded = 1;
    private const int Unknown = 2;

    private readonly BeforeLoad _beforeLoad = new();

    private readonly CompilerTestLogger<CodeSplittingPlanner> _logger = new();

    // Each piece's analysis follows the one settled program without that piece's lambdas, which return Unknown's value. The
    // last follows it whole, and the placer decides on what they reach.
    [Fact]
    public void PlacesTheMethodsByWhatRunsWithoutEachPieceAndWithAll()
    {
        var program = Program([1, 2, 3, 4, 5]);
        _beforeLoad.Without[3] = Before(1, 2);
        _beforeLoad.Without[4] = Before(1, 3);
        _beforeLoad.Without[0] = Before(1, 2, 3, 4);

        var partition = Plan(program, ("a", [3, 5]), ("b", [4]));

        Assert.Equal(SplittingFixtures.Key(NotLoaded), partition.NotLoaded);
        Assert.Equal(_beforeLoad.Plans, partition.Pieces);
        var (placed, library, before, everRun) = Assert.Single(_beforeLoad.Placed);
        Assert.Same(program, placed);
        Assert.Equal([NotLoaded, Unknown], library.Select(Row).Order());
        Assert.Equal(["a", "b"], before.Keys.Order(StringComparer.Ordinal));
        Assert.Same(_beforeLoad.Without[3], before["a"]);
        Assert.Same(_beforeLoad.Without[4], before["b"]);
        Assert.Same(_beforeLoad.Without[0], everRun);
        Assert.Empty(_logger.Messages);
        Assert.Equal(["", "3,5", "4"], _beforeLoad.Analyses
            .Select(analysis => string.Join(',', analysis.Lambdas.Select(Row).Order())).Order(StringComparer.Ordinal));
        Assert.All(_beforeLoad.Analyses, analysis =>
        {
            Assert.Same(BeforeLoad.Settled, analysis.Program);
            Assert.Equal(SplittingFixtures.Key(Unknown), analysis.Unknown.Definition.Key);
        });
        Assert.Same(program, Assert.Single(_beforeLoad.Read));
    }

    [Fact]
    public void AProgramThatLoadsNoPieceKeepsEveryMethodInTheMainModule()
    {
        var partition = Plan(Program([2, 3, 4]), ("a", [3]), ("b", [4]));

        Assert.Empty(partition.Pieces);
        Assert.Empty(_beforeLoad.Analyses);
        Assert.Collection(_logger.Messages,
            message => Assert.StartsWith("Lazily loaded piece 'a' stays in the main module: nothing in the program loads", message),
            message => Assert.StartsWith("Lazily loaded piece 'b' stays in the main module: nothing in the program loads", message));
    }

    // What a lone piece's own analysis does not reach is the piece's, whether or not anything runs it.
    [Fact]
    public void AnalyzesTheProgramOnceForOnePiece()
    {
        _beforeLoad.Without[3] = Before(1, 2);

        Plan(Program([1, 2, 3]), ("a", [3]));

        Assert.Single(_beforeLoad.Analyses);
        Assert.Same(_beforeLoad.Without[3], Assert.Single(_beforeLoad.Placed).EverRun);
    }

    // A piece with a method of either kind is not empty.
    [Fact]
    public void WarnsOfAnEmptyPiece()
    {
        _beforeLoad.Without[3] = _beforeLoad.Without[4] = _beforeLoad.Without[5] = _beforeLoad.Without[0] = Before();
        _beforeLoad.Plans = [new("a", [], []), new("b", [SplittingFixtures.Key(4)], []), new("c", [], ["G"])];

        Plan(Program([1, 2]), ("a", [3]), ("b", [4]), ("c", [5]));

        Assert.StartsWith("Lazily loaded piece 'a' is empty:", Assert.Single(_logger.Messages));
    }

    [Fact]
    public void WarnsNobodyWithoutAWarningLogger()
    {
        _beforeLoad.Without[3] = Before();
        _beforeLoad.Plans = [new("a", [], [])];
        var quiet = NullLogger<CodeSplittingPlanner>.Instance;

        Assert.Empty(Plan(quiet, Program([2]), ("a", [3])).Pieces);
        Assert.Equal(_beforeLoad.Plans, Plan(quiet, Program([1, 2]), ("a", [3])).Pieces);
    }

    // The first piece in order whose analysis fails is reported; any other exception is a compiler bug and surfaces.
    [Fact]
    public void APieceThatCannotBeAnalyzedAloneIsACompilerError()
    {
        _beforeLoad.Failures[3] = new CompilerException(new CompilerDiagnostic(DiagnosticCode.MissingApi, "no such member"));
        _beforeLoad.Failures[4] = new CompilerException(new CompilerDiagnostic(DiagnosticCode.MissingApi, "another"));
        _beforeLoad.Without[0] = Before();

        var failure = Assert.Throws<CompilerException>(() => Plan(Program([1, 2, 3, 4]), ("a", [3]), ("b", [4])));

        Assert.Equal(DiagnosticCode.CompilerInvariant, failure.Diagnostic.Code);
        Assert.Equal("code splitting: lazily loaded piece 'a' could not be analyzed on its own: no such member",
            failure.Diagnostic.Message);
        Assert.Same(_beforeLoad.Failures[3], failure.InnerException);
    }

    [Fact]
    public void AProgramThatCannotBeAnalyzedWithEveryPieceIsACompilerError()
    {
        _beforeLoad.Without[3] = _beforeLoad.Without[4] = Before();
        _beforeLoad.Failures[0] = new CompilerException(new CompilerDiagnostic(DiagnosticCode.MissingApi, "no such member"));

        var failure = Assert.Throws<CompilerException>(() => Plan(Program([1, 2, 3, 4]), ("a", [3]), ("b", [4])));

        Assert.Equal("code splitting: the program could not be analyzed with every piece: no such member", failure.Diagnostic.Message);
    }

    [Fact]
    public void AnyOtherFailureSurfacesAsItIs()
    {
        _beforeLoad.Failures[3] = new InvalidOperationException("bug");

        Assert.Same(_beforeLoad.Failures[3],
            Assert.Throws<InvalidOperationException>(() => Plan(Program([1, 2, 3]), ("a", [3]))));
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var planner = Planner(_logger);
        var metadata = SplittingFixtures.Metadata();
        var preparation = SplittingFixtures.Preparation;
        var program = Program([1]);
        var api = Api();
        var roots = ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>>.Empty;

        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, preparation, program, api, roots));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(metadata, null!, program, api, roots));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(metadata, preparation, null!, api, roots));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(metadata, preparation, program, null!, roots));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(metadata, preparation, program, api, null!));
    }

    private static MethodsBeforeLoad Before(params int[] methods) => new(methods.Select(SplittingFixtures.Key).ToHashSet(), new HashSet<string>());

    private CodeSplittingPartition Plan(ReachableProgram program, params (string Piece, int[] Lambdas)[] roots) =>
        Plan(_logger, program, roots);

    private CodeSplittingPartition Plan(ILogger<CodeSplittingPlanner> logger, ReachableProgram program,
        params (string Piece, int[] Lambdas)[] roots) =>
        Planner(logger).Plan(SplittingFixtures.Metadata(), SplittingFixtures.Preparation, program, Api(),
            roots.ToImmutableSortedDictionary(root => root.Piece,
                root => root.Lambdas.Select(SplittingFixtures.Key).ToImmutableSortedSet(Rows), StringComparer.Ordinal));

    private CodeSplittingPlanner Planner(ILogger<CodeSplittingPlanner> logger) =>
        new(_beforeLoad, _beforeLoad, _beforeLoad, _beforeLoad, _beforeLoad, LargeStackWorkRunnerFactory.Shared, logger);

    private static readonly Comparer<EntityKey> Rows = Comparer<EntityKey>.Create((x, y) => Row(x).CompareTo(Row(y)));

    private static int Row(EntityKey key) => key.MetadataToken & 0xFFFFFF;

    private static CodeSplittingApi Api() => new(
        new[] { NotLoaded, Unknown }.ToDictionary(SplittingFixtures.Key, row => SplittingFixtures.Method(row, $"Method{row}")),
        new HashSet<EntityKey>(), new HashSet<EntityKey> { SplittingFixtures.Key(NotLoaded), SplittingFixtures.Key(Unknown) },
        SplittingFixtures.Key(NotLoaded), SplittingFixtures.Key(Unknown));

    private static MethodInstanceModel Instance(int row) => SplittingFixtures.Instance(SplittingFixtures.Method(row, $"Method{row}"));

    private static ReachableProgram Program(int[] methods) => ValidationTestData.Program() with
    {
        EntryPoint = null,
        Methods = methods.ToImmutableDictionary(SplittingFixtures.Key, SplittingFixtures.Body).ToProgramDictionary(),
    };

    // Answers what the program reaches without the piece of the first lambda (0 with every piece), and places as it is told.
    private sealed class BeforeLoad : IBeforeLoadAnalyzer, ISettledProgramReader, IPieceMethodPlacer, IMethodInstanceResolverFactory,
        IMethodInstanceResolver, ISymbolFormatterFactory
    {
        public Dictionary<int, MethodsBeforeLoad> Without { get; } = [];

        public Dictionary<int, Exception> Failures { get; } = [];

        public static SettledProgram Settled { get; } = new(
            ImmutableDictionary<string, CilMethodBody>.Empty, Array.Empty<MethodInstanceModel>().ToLookup(method => method.Definition.Key));

        public ConcurrentBag<(SettledProgram Program, IReadOnlySet<EntityKey> Lambdas, MethodInstanceModel Unknown)> Analyses { get; } = [];

        public List<ReachableProgram> Read { get; } = [];

        public ImmutableArray<CodeSplittingPiecePlan> Plans { get; set; } = [new("a", [SplittingFixtures.Key(3)], [])];

        public List<(ReachableProgram Program, IReadOnlySet<EntityKey> Library, IReadOnlyDictionary<string, MethodsBeforeLoad> Before,
            MethodsBeforeLoad EverRun)> Placed
        { get; } = [];

        public ImmutableArray<CodeSplittingPiecePlan> Place(ReachableProgram program, IReadOnlySet<EntityKey> library,
            ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> roots,
            IReadOnlyDictionary<string, MethodsBeforeLoad> before, MethodsBeforeLoad everRun)
        {
            Assert.Equal(before.Keys.Order(StringComparer.Ordinal), roots.Keys);
            Placed.Add((program, library, before, everRun));
            return Plans;
        }

        SettledProgram ISettledProgramReader.Read(ReachableProgram program)
        {
            Read.Add(program);
            return Settled;
        }

        public MethodsBeforeLoad Analyze(MetadataCompilationSnapshot metadata, CompilationPreparation preparation,
            SettledProgram program, IReadOnlySet<EntityKey> lambdas, MethodInstanceModel unknown)
        {
            Analyses.Add((program, lambdas, unknown));
            var piece = lambdas.Select(Row).Order().FirstOrDefault();
            return Failures.TryGetValue(piece, out var failure) ? throw failure : Without[piece];
        }

        IMethodInstanceResolver IMethodInstanceResolverFactory.Create(MetadataCompilationSnapshot snapshot) => this;

        ISymbolFormatter ISymbolFormatterFactory.Create(MetadataCompilationSnapshot snapshot) => SplittingFixtures.Symbols;

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
            int ilOffset, CliGenericContext? genericContext = null)
        {
            Assert.Equal("Owner.Method2", methodDisplayName);
            return Instance(metadataToken & 0xFFFFFF);
        }
    }
}
