// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Tests.Splitting;

public sealed class CodeSplittingRootFinderTests : IDisposable
{
    private static readonly string[] Instances = ["B", "A"];

    private const int LoadAsync = 1;
    private const int Forwarder = 2;
    private const int Broken = 3;
    private const int Ordinary = 4;
    private const int Main = 5;
    private const int Lambda = 6;

    private readonly ManagedAssembly _assembly = Load();

    private readonly CompilerTestLogger<CodeSplittingRootFinder> _logger = new();

    // Each method's IL, by its name.
    private readonly Dictionary<string, ImmutableArray<CilInstruction>> _bodies = new(StringComparer.Ordinal);

    public void Dispose() => _assembly.Dispose();

    [Fact]
    public void FindsEachPiecesLambdasInTheReachedMethodsCalls()
    {
        var program = Program((Main, [Call(LoadAsync), Call(Ordinary), Call(LoadAsync), Call(Forwarder), Call(LoadAsync)]));
        var actors = Actors(("two", Lambda + 1, null), ("one", Lambda + 3, null), ("two", Lambda, null), ("two", Lambda, null));

        var roots = Find(actors, program);

        Assert.Equal(["one", "two"], roots.Keys);
        Assert.Equal([Key(Lambda + 3)], roots["one"].ToArray());
        Assert.Equal([Key(Lambda), Key(Lambda + 1)], roots["two"].ToArray());
        // LoadAsync has nothing after its body, and the forwarder two arguments.
        Assert.Equal([0, 0, 2, 0], actors.Trailing);
        Assert.Equal(1, actors.BranchesRead);
        Assert.Empty(_logger.Messages);
    }

    // A piece's lambdas are ordered by their assembly first, then by their row.
    [Fact]
    public void OrdersAPiecesLambdasByAssemblyFirst()
    {
        var later = new EntityKey(new AssemblyIdentity("zz-" + _assembly.Identity.Name), 0x06000001);
        var actors = new Fakes(_bodies, [("one", later, null), ("one", Key(Lambda), null)]);

        var roots = Find(actors, Program((Main, [Call(LoadAsync), Call(LoadAsync)])));

        Assert.Equal([Key(Lambda), later], roots["one"].ToArray());
    }

    // The library's own methods and a body without instructions are not read for calls; a definition reached in several
    // instances is read once, as the first by name.
    [Fact]
    public void ReadsEachReachedDefinitionOnceInOrder()
    {
        var program = Program((LoadAsync, [Call(LoadAsync)]), (Lambda, [Call(LoadAsync)]), (Main, [])) with
        {
            ConstructedMethods = Instances.ToImmutableDictionary(name => name, name => Body(Ordinary, name, [Call(LoadAsync)],
                CliTypeIdentity.Primitive(name, CliValueKind.I4)))
                .ToProgramDictionary(),
        };
        var actors = Actors(("one", Lambda, null), ("one", Lambda, null));

        Find(actors, program);

        Assert.Equal(["Owner.A", $"Owner.Method{Main}", $"Owner.Method{Lambda}"], actors.Read);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReportsACallItCannotSplitUnlessItOnlyHandsABodyOn(bool warns)
    {
        var program = Program((Main, [Call(LoadAsync), Call(Forwarder), Call(LoadAsync)]));

        var roots = Find(Actors((null, 0, "its body is a method group."), (null, 0, "its name is not a constant."), (null, 0, null)),
            program, warns);

        Assert.Empty(roots);
        Assert.Equal(
            warns
                ?
                [
                    $"Owner.Method{Main} calls NetWasm.Splitting.LazyModule.LoadAsync in a way code splitting cannot cut: its body " +
                        "is a method group. The call runs its body from the main module. Pass a constant piece name and a lambda " +
                        "written at the call.",
                    $"Owner.Method{Main} calls Owner.Method{Forwarder} in a way code splitting cannot cut: its name is not a " +
                        "constant. The call runs its body from the main module. Pass a constant piece name and a lambda written " +
                        "at the call.",
                ]
                : [],
            _logger.Messages);
    }

    // A forwarder's attribute is read once however often it is called.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReportsAForwarderWhoseAttributeCannotBeUsedOnce(bool warns)
    {
        var actors = Actors();

        var roots = Find(actors, Program((Main, [Call(Broken), Call(Broken), CallUnknownAssembly(), CallUnknownMethod()])), warns);

        Assert.Empty(roots);
        Assert.Equal([Broken], actors.ForwardersRead);
        Assert.Equal(
            warns ? [$"Owner.Method{Broken} is marked [LazyLoadForwarder], but it has no body. Calls to it are not split."] : [],
            _logger.Messages);
    }

    // The matcher asks for a field's name by the field's instance or by its definition's key.
    [Fact]
    public void TellsTheMatcherTheFieldsNames()
    {
        var field = _assembly.Fields.Values.First();
        var actors = Actors(("one", Lambda, null));
        actors.Fields = [new CilOperand.Entity(field.Key), new CilOperand.FieldInstance(
            new FieldInstanceModel(field with { Name = "Instance" }, SplittingFixtures.Instance(Method(Main)).DeclaringType,
                CliTypeIdentity.Primitive("i4", CliValueKind.I4)))];

        Find(actors, Program((Main, [Call(LoadAsync)])));

        Assert.Equal(new List<string?> { field.Name, "Instance" }, actors.FieldNames);
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var actors = Actors();
        var finder = new CodeSplittingRootFinder(actors, actors, actors, actors, actors, _logger);
        var program = Program();

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, program, Api()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Metadata(), null!, Api()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Metadata(), program, null!));
    }

    private ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> Find(Fakes actors, ReachableProgram program,
        bool warns = true) =>
        new CodeSplittingRootFinder(actors, actors, actors, actors, actors,
            warns ? _logger : NullLogger<CodeSplittingRootFinder>.Instance).Find(Metadata(), program, Api());

    // Any assembly with a field: the finder reads names and attributes from it, never code.
    private static ManagedAssembly Load() => new ManagedAssemblyLoader(
        new ManagedAssemblyImageReader(),
        new ValueTypeDefinitionStackKindResolver(),
        new NativeImportDeclarationReader(new NativeParameterFactsReader(), new NativeImportAttributeReader()),
        new NativeCallbackDeclarationReader()).Load(typeof(ControlFlowGraph).Assembly.Location, ImmutableDictionary<string, string>.Empty);

    private EntityKey Key(int row) => new(_assembly.Identity, 0x06000000 | row);

    private MethodDefinitionModel Method(int row) => SplittingFixtures.Method(row, $"Method{row}") with { Key = Key(row) };

    private MetadataCompilationSnapshot Metadata() => new([_assembly], _assembly.Identity, [], [], []);

    private CodeSplittingApi Api() => new(
        Enumerable.Range(1, 9).ToDictionary(Key, Method), new HashSet<EntityKey> { Key(LoadAsync) },
        new HashSet<EntityKey> { Key(LoadAsync) }, default, default);

    private Fakes Actors(params (string? Piece, int Lambda, string? Reason)[] matches) =>
        new(_bodies, matches.Select(match => (match.Piece, match.Lambda == 0 ? default : Key(match.Lambda), match.Reason)));

    private CilInstruction Call(int row) => Call(Key(row));

    // A method of an assembly the compile did not load, and one its metadata does not list.
    private static CilInstruction CallUnknownAssembly() => Call(SplittingFixtures.Key(Ordinary));

    private CilInstruction CallUnknownMethod() => Call(Key(77));

    private static CilInstruction Call(EntityKey key) => new(0, 5, CilOperation.Call, new CilOperand.Entity(key));

    private ReachableProgram Program(params (int Row, CilInstruction[] Calls)[] methods) => ValidationTestData.Program() with
    {
        Methods = methods.ToImmutableDictionary(method => Key(method.Row),
            method => Body(method.Row, $"Method{method.Row}", method.Calls)).ToProgramDictionary(),
    };

    private ManagedMethodBody Body(int row, string name, CilInstruction[] calls, params CliTypeIdentity[] arguments)
    {
        var method = Method(row) with { Name = name };
        _bodies[name] = calls.Length == 0
            ? []
            : [.. calls, new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(0))];
        return ValidationTestData.ManagedMethodBody([new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())],
            method, SplittingFixtures.Instance(method) with { MethodArguments = [.. arguments] });
    }

    // Matches the split calls in order, as given.
    private sealed class Fakes(Dictionary<string, ImmutableArray<CilInstruction>> bodies,
        IEnumerable<(string? Piece, EntityKey Lambda, string? Reason)> matches) : IMethodBodyReaderFactory, IMethodBodyReader,
        ISymbolFormatterFactory, IIncomingBranchesFactory, IIncomingBranches, ILazyLoadForwarderReader, ISplitCallMatcher
    {
        private readonly Queue<(string? Piece, EntityKey Lambda, string? Reason)> _matches = new(matches);

        public List<string> Read { get; } = [];

        public List<int> Trailing { get; } = [];

        public List<int> ForwardersRead { get; } = [];

        public int BranchesRead { get; private set; }

        public CilOperand[] Fields { get; set; } = [];

        public string?[] FieldNames { get; private set; } = [];

        IMethodBodyReader IMethodBodyReaderFactory.Create(MetadataCompilationSnapshot snapshot, RuntimeAsyncLowering? lowering) => this;

        ISymbolFormatter ISymbolFormatterFactory.Create(MetadataCompilationSnapshot snapshot) => SplittingFixtures.Symbols;

        IIncomingBranches IIncomingBranchesFactory.Create(ImmutableArray<CilInstruction> instructions)
        {
            BranchesRead++;
            return this;
        }

        public bool EnteredFromOutside(int first, int last) => throw new NotSupportedException();

        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => throw new NotSupportedException();

        public CilMethodBody ReadMethodBody(MethodInstanceModel method)
        {
            Read.Add($"Owner.{method.Definition.Name}");
            return new(method.Definition, 1, [], [.. bodies[method.Definition.Name]
                .Select((instruction, offset) => instruction with { Offset = offset, NextOffset = offset + 1 })]);
        }

        (int? Trailing, string? Reason) ILazyLoadForwarderReader.Read(MetadataReader reader, int token, int parameterCount)
        {
            ForwardersRead.Add(token & 0xFFFFFF);
            return (token & 0xFFFFFF) switch { Forwarder => (2, null), Broken => (null, "it has no body."), _ => (null, null) };
        }

        public (string? Piece, EntityKey Lambda, string? Reason) Match(ImmutableArray<CilInstruction> instructions,
            IIncomingBranches branches, int call, IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods,
            Func<CilOperand, string?> fieldName, int trailing = 0)
        {
            Assert.Same(this, branches);
            Trailing.Add(trailing);
            FieldNames = [.. Fields.Select(fieldName)];
            return _matches.Dequeue();
        }
    }
}
