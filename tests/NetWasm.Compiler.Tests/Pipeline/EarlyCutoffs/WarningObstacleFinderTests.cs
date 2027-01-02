// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// A build that is served from the last compile repeats its warnings, so an edited method may have none, before or after. One that is only
// compiled again has those it had.
public sealed class WarningObstacleFinderTests
{
    private static readonly MethodInstanceModel Edited = EditedMethodFixtures.Method(1);
    private static readonly MethodInstanceModel Other = EditedMethodFixtures.Method(2);
    private static readonly CompilationInputChanges Changed = Changes(Edited.Definition.Key.MetadataToken);
    private static readonly ISymbolFormatter Symbols = ValidationTestData.Symbols();
    private static readonly CompilationPreparation Preparation = EditedMethodFixtures.Preparation();

    [Fact]
    public void OnlyAWarningOfTheEditedMethodIsAnObstacle()
    {
        Assert.Equal($"the last compile warned of {Name(Edited)} (NW1019)", Find([Warning(Other), Warning(Edited)]));
        Assert.Null(Find([Warning(Other)]));
        Assert.Null(Find([]));
    }

    // Asked of the methods as they are written, and of no other.
    [Fact]
    public void AWarningTheEditedMethodGetsIsAnObstacle()
    {
        var analyzed = EditedMethodFixtures.Edited(EditedMethodFixtures.Analysis(Edited), EditedMethodFixtures.Analysis(EditedMethodFixtures.Instantiation(3)));
        var written = EditedMethodFixtures.Analysis(Edited).Body;
        var collector = new Collector(Warning(Edited));

        Assert.Equal($"the compiler warns of {Name(Edited)} (NW1019)",
            new WarningObstacleFinder(collector).Find(analyzed with { Written = [written, analyzed.Written[1]] }, [], Changed, Symbols, Preparation));
        Assert.Empty(collector.Asked!.Methods);
        Assert.Equal([written, analyzed.Written[1]], collector.Asked.ConstructedMethods.Values.OrderBy(static body => body.Method.CanonicalName.Length));
    }

    // The settled code still has the query, so the program answers it as it runs, or the build warns of it.
    [Theory]
    [InlineData("System.Reflection.MemberInfo", "GetCustomAttributes", true)]
    [InlineData("System.Reflection.MemberInfo", "get_Name", false)]
    [InlineData("App.Queries", "GetCustomAttributes", false)]
    public void AQueryTheReductionsLeftIsAnObstacle(string type, string method, bool obstacle)
    {
        Assert.Equal(obstacle ? Asks : null, new WarningObstacleFinder(new Collector()).Find(Asking(Edited, 1, type, method), [], Changed, Symbols, Preparation));
    }

    // Nobody edited the method, so its code asks what it asked, and the last compile told of each query it left. One that it answered is
    // left here too, and then there is one more than it told of. Other kinds of warnings and other methods' say nothing of its queries.
    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(2, 2, false)]
    [InlineData(1, 0, true)]
    [InlineData(2, 1, true)]
    public void AMethodThatIsOnlyCompiledAgainKeepsItsQueries(int left, int told, bool obstacle)
    {
        ImmutableArray<ProgramWarning> kept = [.. Enumerable.Range(0, told).Select(static number => Warning(Edited) with { Text = $"query {number}" }), Warning(Other), Warning(Edited) with { Code = DiagnosticCode.MissingApi }];

        Assert.Equal(obstacle ? Asks : null, new WarningObstacleFinder(new Collector()).Find(Asking(Edited, left), kept, Unchanged, Symbols, Preparation));
        Assert.Equal($"the last compile warned of {Name(Edited)} ({kept.First(static warning => warning.Method == Name(Edited)).Id})",
            new WarningObstacleFinder(new Collector()).Find(Asking(Edited, left), kept, Changed, Symbols, Preparation));
    }

    // The warnings name the definition, so nobody knows which instantiation left the query.
    [Fact]
    public void AnInstantiationsQueryIsAnObstacle()
    {
        var instance = EditedMethodFixtures.Instantiation(1);

        Assert.Equal($"{Name(instance)} asks for attributes, which only a full compile answers or warns of",
            new WarningObstacleFinder(new Collector()).Find(Asking(instance, 1), [Warning(instance)], Unchanged, Symbols, Preparation));
    }

    // A method that the edit reaches first may have a warning too, and code that names a member of another assembly loses it with an edit of that one.
    [Fact]
    public void AWarningThatAMethodDidNotHaveIsAnObstacle()
    {
        Assert.Null(Find([Warning(Edited)], Unchanged, Warning(Edited)));
        Assert.Equal($"the compiler warns of {Name(Edited)} (NW1019)", Find([Warning(Other)], Unchanged, Warning(Edited)));
        Assert.Equal($"the compiler warns of {Name(Edited)} (NW1019)", Find([Warning(Edited)], Unchanged, Warning(Edited), Warning(Edited) with { Text = "another" }));
    }

    // An added method and one that is back are the edit's too.
    [Fact]
    public void EveryMethodOfTheEditIsAsked()
    {
        var token = Edited.Definition.Key.MetadataToken;
        var name = Edited.Definition.Key.Assembly.Name;

        Assert.All(new AssemblyInputDelta[] { new(name, AssemblyInputChange.BodiesChanged, []) { Added = [token] }, new(name, AssemblyInputChange.BodiesChanged, []) { Returned = [token] } },
            delta => Assert.NotNull(Find([Warning(Edited)], new([delta], 0))));
        Assert.Null(Find([Warning(Edited)], new([new("Elsewhere", AssemblyInputChange.BodiesChanged, [token])], 0)));
    }

    [Fact]
    public void NeedsACollectorAndAWholeRequest()
    {
        var finder = new WarningObstacleFinder(new Collector());
        var analyzed = EditedMethodFixtures.Edited();

        Assert.Throws<ArgumentNullException>("warnings", static () => new WarningObstacleFinder(null!));
        Assert.Throws<ArgumentNullException>("analyzed", () => finder.Find(null!, [], Changed, Symbols, Preparation));
        Assert.Throws<ArgumentNullException>("changes", () => finder.Find(analyzed, [], null!, Symbols, Preparation));
        Assert.Throws<ArgumentNullException>("symbols", () => finder.Find(analyzed, [], Changed, null!, Preparation));
        Assert.Throws<ArgumentNullException>("preparation", () => finder.Find(analyzed, [], Changed, Symbols, null!));
    }

    private static readonly string Asks = $"{Name(Edited)} asks for attributes, which only a full compile answers or warns of";

    private static readonly CompilationInputChanges Unchanged = Changes(Other.Definition.Key.MetadataToken);

    private static CompilationInputChanges Changes(int token) => new([new(Edited.Definition.Key.Assembly.Name, AssemblyInputChange.BodiesChanged, [token])], 0);

    private static string? Find(ImmutableArray<ProgramWarning> kept) => Find(kept, Changed);

    private static string? Find(ImmutableArray<ProgramWarning> kept, CompilationInputChanges changes, params ProgramWarning[] now) =>
        new WarningObstacleFinder(new Collector(now)).Find(EditedMethodFixtures.Edited(EditedMethodFixtures.Analysis(Edited)), kept, changes, Symbols, Preparation);

    // A method whose settled code has so many queries.
    private static EditedMethods Asking(MethodInstanceModel method, int queries, string type = "System.Reflection.MemberInfo", string query = "GetCustomAttributes")
    {
        var dot = type.LastIndexOf('.');
        var called = Other with
        {
            DeclaringType = CliTypeIdentity.Named(new("NetWasm.CoreLib"), type[..dot], type[(dot + 1)..], isValueType: false),
            Definition = Other.Definition with { Name = query },
        };
        CilInstruction[] asking = [.. Enumerable.Range(0, queries).SelectMany(number => new CilInstruction[]
        {
            new(2 * number, 2 * number + 1, CilOperation.LoadFunction, new CilOperand.MethodInstance(called)),
            new(2 * number + 1, 2 * number + 2, CilOperation.Pop, new CilOperand.None()),
        }), new(2 * queries, 2 * queries + 1, CilOperation.Return, new CilOperand.None())];
        return EditedMethodFixtures.Edited(EditedMethodFixtures.Analysis(method, asking));
    }

    private static string Name(MethodInstanceModel method) => Symbols.Format(method.Definition);

    private static ProgramWarning Warning(MethodInstanceModel method) => new(DiagnosticCode.UnplannedAttributeQuery, Name(method), "the query throws");

    private sealed class Collector(params ProgramWarning[] warnings) : IProgramWarningCollector
    {
        public ReachableProgram? Asked { get; private set; }

        public ImmutableArray<ProgramWarning> Collect(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
        {
            Asked = program;
            return [.. warnings];
        }
    }
}
