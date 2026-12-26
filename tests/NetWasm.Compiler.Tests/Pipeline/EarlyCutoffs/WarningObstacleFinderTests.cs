// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// A build that is served from the last compile repeats its warnings, so an edited method may have none, before or after.
public sealed class WarningObstacleFinderTests
{
    private static readonly MethodInstanceModel Edited = EditedMethodFixtures.Method(1);
    private static readonly MethodInstanceModel Other = EditedMethodFixtures.Method(2);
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
            new WarningObstacleFinder(collector).Find(analyzed with { Written = [written, analyzed.Written[1]] }, [], Symbols, Preparation));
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
        var dot = type.LastIndexOf('.');
        var called = Other with
        {
            DeclaringType = CliTypeIdentity.Named(new("NetWasm.CoreLib"), type[..dot], type[(dot + 1)..], isValueType: false),
            Definition = Other.Definition with { Name = method },
        };
        var analyzed = EditedMethodFixtures.Edited(EditedMethodFixtures.Analysis(Edited,
            new CilInstruction(0, 1, CilOperation.LoadFunction, new CilOperand.MethodInstance(called)),
            new CilInstruction(1, 2, CilOperation.Pop, new CilOperand.None()),
            new CilInstruction(2, 3, CilOperation.Return, new CilOperand.None())));

        Assert.Equal(obstacle ? $"{Name(Edited)} asks for attributes, which only a full compile answers or warns of" : null,
            new WarningObstacleFinder(new Collector()).Find(analyzed, [], Symbols, Preparation));
    }

    [Fact]
    public void NeedsACollectorAndAWholeRequest()
    {
        var finder = new WarningObstacleFinder(new Collector());
        var analyzed = EditedMethodFixtures.Edited();

        Assert.Throws<ArgumentNullException>("warnings", static () => new WarningObstacleFinder(null!));
        Assert.Throws<ArgumentNullException>("analyzed", () => finder.Find(null!, [], Symbols, Preparation));
        Assert.Throws<ArgumentNullException>("symbols", () => finder.Find(analyzed, [], null!, Preparation));
        Assert.Throws<ArgumentNullException>("preparation", () => finder.Find(analyzed, [], Symbols, null!));
    }

    private static string? Find(ImmutableArray<ProgramWarning> kept) =>
        new WarningObstacleFinder(new Collector()).Find(EditedMethodFixtures.Edited(EditedMethodFixtures.Analysis(Edited)), kept, Symbols, Preparation);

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
