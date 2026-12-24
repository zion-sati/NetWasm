// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Tests.Splitting;

// The program reaches methods 1 to 9: NotLoaded is 1, Unknown 2, and lambda n of piece p is given by each test.
public sealed class CodeSplittingPlannerTests
{
    private const int NotLoaded = 1;
    private const int Unknown = 2;

    private readonly Reachability _reachability = new();

    private readonly CompilerTestLogger<CodeSplittingPlanner> _logger = new();

    // Method 5 and G<5> run only once "a" has loaded; 6 is needed by both pieces, and 7 runs before either.
    [Fact]
    public void AMethodOnlyOnePieceNeedsMovesToThatPiece()
    {
        _reachability.Without[3] = new([1, 2, 3, 4, 7], ["G4"]);
        _reachability.Without[4] = new([1, 2, 3, 4, 5, 7], ["G5"]);

        var partition = Plan(Program([1, 2, 3, 4, 5, 6, 7], ["G4", "G5", "G6"]), ("a", [3]), ("b", [4]));

        Assert.Equal(SplittingFixtures.Key(NotLoaded), partition.NotLoaded);
        AssertPiece(partition.Pieces[0], "a", [3, 5], ["G5"]);
        AssertPiece(partition.Pieces[1], "b", [4], ["G4"]);
        Assert.Empty(_logger.Messages);
    }

    // Each piece's analysis replaces its own lambdas with Unknown and is held to the whole program's fact answers.
    [Fact]
    public void AnalyzesTheProgramWithoutEachPiecesLambdas()
    {
        var facts = new ProgramFactAnswers(true, false, []);
        var program = Program([1, 2, 3, 4, 5], []) with { Facts = facts };
        _reachability.Without[3] = _reachability.Without[4] = new([1, 2], []);

        Plan(program, ("a", [3, 5]), ("b", [4]));

        Assert.Equal([[3, 5], [4]], _reachability.Stubs.Select(stubs => stubs.Bodies.Select(Row).Order().ToArray())
            .OrderBy(rows => rows[0]));
        Assert.All(_reachability.Stubs, stubs =>
        {
            Assert.Same(facts, stubs.HeldFacts);
            Assert.Equal(SplittingFixtures.Key(Unknown), stubs.Unknown.Definition.Key);
        });
    }

    // A lambda two pieces share belongs to neither.
    [Fact]
    public void ALambdaOfTwoPiecesStaysInTheMainModule()
    {
        _reachability.Without[3] = _reachability.Without[4] = new([1, 2], []);

        var partition = Plan(Program([1, 2, 3, 4, 5], []), ("a", [3, 5]), ("b", [4, 5]));

        AssertPiece(partition.Pieces[0], "a", [3], []);
        AssertPiece(partition.Pieces[1], "b", [4], []);
    }

    // The host and the runtime find an export, the entry point, a module initializer, a native or host callback and a
    // generated callee in the main module, whatever a piece's analysis says.
    [Fact]
    public void WhatTheHostAndTheRuntimeCallStaysInTheMainModule()
    {
        _reachability.Without[3] = new([], []);
        var constructed = Body(20, "G1");
        var program = Program([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11], ["G1", "G2"]) with
        {
            EntryPoint = SplittingFixtures.Method(4, "Main"),
            Exports = [new("export", SplittingFixtures.Key(5))],
            ModuleInitializers = [SplittingFixtures.Key(6)],
            NativeCallbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("callback", Instance(7)),
            HostCallbacks = [new(SplittingFixtures.Key(8), 0, Instance(9), "invoke")],
            GeneratedCallees = [Instance(10).CanonicalName, constructed.Method.CanonicalName],
        };

        var partition = Plan(program, ("a", [3]));

        AssertPiece(Assert.Single(partition.Pieces), "a", [3, 11], ["G2"]);
    }

    [Fact]
    public void AProgramThatLoadsNoPieceKeepsEveryMethodInTheMainModule()
    {
        var partition = Plan(Program([2, 3, 4], []), ("a", [3]), ("b", [4]));

        Assert.Empty(partition.Pieces);
        Assert.Empty(_reachability.Stubs);
        Assert.Collection(_logger.Messages,
            message => Assert.StartsWith("Lazily loaded piece 'a' stays in the main module: nothing in the program loads", message),
            message => Assert.StartsWith("Lazily loaded piece 'b' stays in the main module: nothing in the program loads", message));
    }

    [Fact]
    public void WarnsOfAPieceTheMainModuleOrAnotherPieceEmpties()
    {
        _reachability.Without[3] = new([1, 2, 3], []);

        var partition = Plan(Program([1, 2], []), ("a", [3]));

        AssertPiece(Assert.Single(partition.Pieces), "a", [], []);
        Assert.StartsWith("Lazily loaded piece 'a' is empty:", Assert.Single(_logger.Messages));
    }

    [Fact]
    public void WarnsNobodyWithoutAWarningLogger()
    {
        _reachability.Without[3] = new([1, 2, 3], []);
        var quiet = NullLogger<CodeSplittingPlanner>.Instance;

        Assert.Empty(Plan(quiet, Program([2], []), ("a", [3])).Pieces);
        AssertPiece(Assert.Single(Plan(quiet, Program([1, 2], []), ("a", [3])).Pieces), "a", [], []);
    }

    // The first piece in order whose analysis fails is reported; any other exception is a compiler bug and surfaces.
    [Fact]
    public void APieceThatCannotBeAnalyzedAloneIsACompilerError()
    {
        _reachability.Failures[3] = new CompilerException(new CompilerDiagnostic(DiagnosticCode.MissingApi, "no such member"));
        _reachability.Failures[4] = new CompilerException(new CompilerDiagnostic(DiagnosticCode.MissingApi, "another"));

        var failure = Assert.Throws<CompilerException>(() => Plan(Program([1, 2, 3, 4], []), ("a", [3]), ("b", [4])));

        Assert.Equal(DiagnosticCode.CompilerInvariant, failure.Diagnostic.Code);
        Assert.Equal("code splitting: lazily loaded piece 'a' could not be analyzed on its own: no such member",
            failure.Diagnostic.Message);
        Assert.Same(_reachability.Failures[3], failure.InnerException);
    }

    [Fact]
    public void AnyOtherFailureSurfacesAsItIs()
    {
        _reachability.Failures[3] = new InvalidOperationException("bug");

        Assert.Same(_reachability.Failures[3],
            Assert.Throws<InvalidOperationException>(() => Plan(Program([1, 2, 3], []), ("a", [3]))));
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var planner = Planner(_logger);
        var metadata = SplittingFixtures.Metadata();
        var preparation = SplittingFixtures.Preparation;
        var program = Program([1], []);
        var api = Api();
        var roots = ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>>.Empty;

        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, preparation, program, api, roots));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(metadata, null!, program, api, roots));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(metadata, preparation, null!, api, roots));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(metadata, preparation, program, null!, roots));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(metadata, preparation, program, api, null!));
    }

    private static void AssertPiece(CodeSplittingPiecePlan piece, string name, int[] methods, string[] constructed)
    {
        Assert.Equal(name, piece.Name);
        Assert.Equal(methods, piece.Methods.Select(Row).Order());
        Assert.Equal(constructed, piece.ConstructedMethods.Order(StringComparer.Ordinal));
    }

    private CodeSplittingPartition Plan(ReachableProgram program, params (string Piece, int[] Lambdas)[] roots) =>
        Plan(_logger, program, roots);

    private CodeSplittingPartition Plan(ILogger<CodeSplittingPlanner> logger, ReachableProgram program,
        params (string Piece, int[] Lambdas)[] roots) =>
        Planner(logger).Plan(SplittingFixtures.Metadata(), SplittingFixtures.Preparation, program, Api(),
            roots.ToImmutableSortedDictionary(root => root.Piece,
                root => root.Lambdas.Select(SplittingFixtures.Key).ToImmutableSortedSet(Rows), StringComparer.Ordinal));

    private CodeSplittingPlanner Planner(ILogger<CodeSplittingPlanner> logger) =>
        new(_reachability, _reachability, _reachability, LargeStackWorkRunner.Shared, logger);

    private static readonly Comparer<EntityKey> Rows = Comparer<EntityKey>.Create((x, y) => Row(x).CompareTo(Row(y)));

    private static int Row(EntityKey key) => key.MetadataToken & 0xFFFFFF;

    private static CodeSplittingApi Api() => new(
        new[] { NotLoaded, Unknown }.ToDictionary(SplittingFixtures.Key, row => SplittingFixtures.Method(row, $"Method{row}")),
        new HashSet<EntityKey>(), new HashSet<EntityKey> { SplittingFixtures.Key(NotLoaded), SplittingFixtures.Key(Unknown) },
        SplittingFixtures.Key(NotLoaded), SplittingFixtures.Key(Unknown));

    private static MethodInstanceModel Instance(int row) => SplittingFixtures.Instance(SplittingFixtures.Method(row, $"Method{row}"));

    private static ManagedMethodBody Body(int row, string name)
    {
        var method = SplittingFixtures.Method(row, name);
        return ValidationTestData.ManagedMethodBody([new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())],
            method, SplittingFixtures.Instance(method));
    }

    // A program of methods by definition and of instances (Gn, whose definition is method 19 + n) by name.
    private static ReachableProgram Program(int[] methods, string[] constructed) => ValidationTestData.Program() with
    {
        EntryPoint = null,
        Methods = methods.ToImmutableDictionary(SplittingFixtures.Key, row => Body(row, $"Method{row}")).ToProgramDictionary(),
        ConstructedMethods = constructed.ToImmutableDictionary(name => name, name => Body(19 + int.Parse(name[1..], CultureInfo.InvariantCulture), name))
            .ToProgramDictionary(),
    };

    // Answers what the program reaches without the piece of the first lambda stubbed out.
    private sealed class Reachability : IProgramReachabilityBuilder, IMethodInstanceResolverFactory, IMethodInstanceResolver,
        ISymbolFormatterFactory
    {
        public Dictionary<int, (int[] Methods, string[] Constructed)> Without { get; } = [];

        public Dictionary<int, Exception> Failures { get; } = [];

        public ConcurrentBag<CodeSplittingStubs> Stubs { get; } = [];

        public ProgramReachability Reach(MetadataCompilationSnapshot metadata, CompilationPreparation preparation,
            CodeSplittingStubs? stubs)
        {
            Stubs.Add(stubs!);
            var piece = stubs!.Bodies.Min(Row);
            if (Failures.TryGetValue(piece, out var failure)) throw failure;
            var (methods, constructed) = Without[piece];
            return new(Program(methods, constructed), null!, null!, null!, null!, null!, null!, null!, null!, null!);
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
