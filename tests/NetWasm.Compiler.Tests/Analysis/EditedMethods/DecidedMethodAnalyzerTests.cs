// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures;

namespace NetWasm.Compiler.Tests.Analysis.EditedMethods;

public sealed class DecidedMethodAnalyzerTests
{
    private static readonly MethodInstanceModel Compares = Method(1, "Compares");
    private static readonly EditedProgram Program = new([], new Dictionary<EntityKey, string>());
    private static readonly InputFingerprint Before = new(1, 1), After = new(2, 2);

    [Fact]
    public void AClosedComparisonIsFoldedAndTheRestIsAnalyzedAgain()
    {
        var actors = new Actors();

        var decided = Analyzer(actors).Analyze(Compares, Program);

        Assert.Same(actors.Group, Assert.Single(actors.Folded!));
        Assert.Equal((Compares, actors.FoldedBody.Body), actors.Decided);
        Assert.Empty(decided.Analysis.TypeSwitchGroups);
        // What it adds is checked item by item, with the code behind each comparison that stays.
        Assert.Equal([After], decided.Analysis.Items);
        // What it was and adds is what the program's other methods are compared by.
        Assert.Equal((actors.Settled.Written, actors.Settled.Contribution), (decided.Written, decided.Contribution));
    }

    [Fact]
    public void ABodyWithoutAClosedComparisonStaysAsItIs()
    {
        var actors = new Actors { Closed = [] };

        Assert.Empty(Analyzer(actors).Analyze(Compares, Program).Analysis.TypeSwitchGroups);
        Assert.Null(actors.Folded);
        Assert.Equal((Compares, actors.Settled.Analysis.Body.Body), actors.Decided);
    }

    [Fact]
    public void AMethodWithoutComparisonsStays()
    {
        var plain = new Actors();
        plain.Settled = plain.Settled with { Analysis = plain.Settled.Analysis with { TypeSwitchGroups = [] } };
        Assert.Same(plain.Settled, Analyzer(plain).Analyze(Compares, Program));
        Assert.Null(plain.Decided);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var actors = new Actors();
        Assert.Throws<ArgumentNullException>("inner", () => new DecidedMethodAnalyzer(null!, actors, actors, actors));
        Assert.Throws<ArgumentNullException>("folded", () => new DecidedMethodAnalyzer(actors, null!, actors, actors));
        Assert.Throws<ArgumentNullException>("bodies", () => new DecidedMethodAnalyzer(actors, actors, null!, actors));
        Assert.Throws<ArgumentNullException>("code", () => new DecidedMethodAnalyzer(actors, actors, actors, null!));
    }

    private static DecidedMethodAnalyzer Analyzer(Actors actors) => new(actors, actors, actors, actors);

    private sealed class Actors : ISettledMethodAnalyzer, IFoldedComparisonFinder, ITypeSwitchBodyFolder, IDecidedCodeAnalyzer
    {
        public Actors()
        {
            var analysis = EditedMethodFixtures.Analysis(Compares);
            Group = new(new(CliTypeIdentity.Named(new("App"), "", "Compared", false), [], []), -1, analysis.Instructions, [], []);
            Settled = new(analysis.Body, analysis with { TypeSwitchGroups = [Group], Items = [Before] }, new(3, 3));
            Closed = [Group];
            FoldedBody = EditedMethodFixtures.Analysis(Method(2, "Folded")).Body;
        }

        public TypeSwitchGroup Group { get; }

        public SettledMethod Settled { get; set; }

        public ImmutableArray<TypeSwitchGroup> Closed { get; init; }

        public ManagedMethodBody FoldedBody { get; }

        public IReadOnlyList<TypeSwitchGroup>? Folded { get; private set; }

        public (MethodInstanceModel Method, CilMethodBody Body)? Decided { get; private set; }

        SettledMethod ISettledMethodAnalyzer.Analyze(MethodInstanceModel method, EditedProgram program)
        {
            Assert.Same(Program, program);
            return Settled;
        }

        public ImmutableArray<TypeSwitchGroup> Find(ReachableMethodAnalysis method)
        {
            Assert.Same(Settled.Analysis, method);
            return Closed;
        }

        public ManagedMethodBody Fold(ManagedMethodBody managed, IReadOnlyList<TypeSwitchGroup> closed)
        {
            Assert.Same(Settled.Analysis.Body, managed);
            Folded = closed;
            return FoldedBody;
        }

        ReachableMethodAnalysis IDecidedCodeAnalyzer.Analyze(MethodInstanceModel method, CilMethodBody body)
        {
            Decided = (method, body);
            return EditedMethodFixtures.Analysis(Compares) with { Items = [After] };
        }
    }
}
