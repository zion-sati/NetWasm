// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// A type switch fold's rounds: which methods fold, where the folded bodies go and what the round reports, over fakes of the
// kept fold check, the closed groups and the body fold.
public sealed class TypeSwitchFolderTests
{
    private static readonly CliTypeIdentity X = Named("X");
    private static readonly CliTypeIdentity Y = Named("Y");

    private readonly Verifier _verifier = new();
    private readonly Groups _groups = new();
    private readonly BodyFolds _bodies = new();
    private readonly Rounds _rounds = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchFolder(null!, _groups, _bodies, _rounds));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchFolder(_verifier, null!, _bodies, _rounds));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchFolder(_verifier, _groups, null!, _rounds));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchFolder(_verifier, _groups, _bodies, null!));
        Assert.Throws<ArgumentNullException>(() => Folder().Fold(null!));
    }

    [Fact]
    public void AClosureWithComparisonsThatCanStillOpenFailsBeforeAnythingIsChecked()
    {
        var ledger = new TypeSwitchLedger();
        ledger.File(MethodAnalysis(1, Group(X)));

        var failure = Assert.Throws<InvalidOperationException>(() => Folder().Fold(new Bodies().Request(ledger)));

        Assert.Contains("can still open", failure.Message, StringComparison.Ordinal);
        Assert.Equal(0, _verifier.Calls);
    }

    [Fact]
    public void TheVerifierIsGivenTheLedgerTheRewrittenBodiesAndTheLastBuildsFolds()
    {
        var analysis = MethodAnalysis(1, Group(X));
        _groups.Answers[analysis.Method.CanonicalName] = new([analysis.TypeSwitchGroups[0]], []);
        var folder = Folder();
        var ledger = Finished([], analysis);
        var rewritten = ImmutableDictionary<string, CilMethodBody>.Empty.Add("M", analysis.Body.Body);

        folder.Fold(new Bodies().Request(ledger, rewritten));
        folder.Fold(new Bodies().Request(ledger, rewritten));

        Assert.Same(ledger, _verifier.Ledgers[0]);
        Assert.Same(rewritten, _verifier.Rewritten[0]);
        Assert.Empty(_verifier.Folds[0]);
        Assert.Equal([X], _verifier.Folds[1][analysis.Method.CanonicalName]);
    }

    [Fact]
    public void AMethodWithClosedGroupsHasItsFoldedBodyPutInPlaceOfItsSource()
    {
        var analysis = MethodAnalysis(1, Group(X), Group(X));
        var bodies = new Bodies();
        _groups.Answers[analysis.Method.CanonicalName] = new([.. analysis.TypeSwitchGroups], []);

        var ledger = Finished([], analysis);
        var folded = Folder().Fold(bodies.Request(ledger));

        Assert.Equal([X], folded);
        Assert.Equal([analysis.Method.CanonicalName], ledger.Folded);
        Assert.Same(_bodies.Folded, bodies.Methods[analysis.Method.Definition.Key]);
        Assert.Same(analysis.Body, _bodies.Source);
        Assert.Equal(analysis.TypeSwitchGroups, _bodies.Closed);
        Assert.Empty(bodies.Constructed);
        var round = Assert.Single(_rounds.Seen);
        Assert.Equal((1, 2, 1, 1, 0, false, 1), Counts(round));
        Assert.Equal([X.CanonicalName], round.FoldedTypes);
    }

    [Fact]
    public void AConstructedMethodsFoldedBodyIsPutInPlaceOfItsConstructedBody()
    {
        var generic = Method("Fixture.Owner", "Resolve1", 1);
        var method = new MethodInstanceModel(generic.Definition, generic.DeclaringType, [Y], generic.Signature);
        var analysis = MethodAnalysis(method, Group(X));
        var bodies = new Bodies();
        _groups.Answers[method.CanonicalName] = new([analysis.TypeSwitchGroups[0]], []);

        Folder().Fold(bodies.Request(Finished([], analysis)));

        Assert.Empty(bodies.Methods);
        Assert.Same(_bodies.Folded, bodies.Constructed[method.CanonicalName]);
    }

    [Fact]
    public void AMethodWithNoClosedGroupIsNotFoldedAndItsOpenTypesAreKept()
    {
        var analysis = MethodAnalysis(1, Group(X), Group(Y));
        var bodies = new Bodies();
        _groups.Answers[analysis.Method.CanonicalName] = new([], [X, Y]);

        Assert.Empty(Folder().Fold(bodies.Request(Finished([], analysis))));

        Assert.Empty(bodies.Methods);
        Assert.Equal(0, _bodies.Calls);
        var round = Assert.Single(_rounds.Seen);
        Assert.Equal((1, 2, 1, 0, 2, false, 0), Counts(round));
        Assert.Equal([X.CanonicalName, Y.CanonicalName], round.KeptTypes.OrderBy(name => name, StringComparer.Ordinal));
        Assert.Same(analysis.Body, Assert.Single(round.Compared));
    }

    // A type folded in one method and open in another is folded.
    [Fact]
    public void ATypeFoldedInOneMethodAndOpenInAnotherIsFoldedNotKept()
    {
        var first = MethodAnalysis(1, Group(X));
        var second = MethodAnalysis(2, Group(X), Group(Y));
        _groups.Answers[first.Method.CanonicalName] = new([first.TypeSwitchGroups[0]], []);
        _groups.Answers[second.Method.CanonicalName] = new([], [X, Y]);

        var folded = Folder().Fold(new Bodies().Request(Finished([], first, second)));

        Assert.Equal([X], folded);
        var round = Assert.Single(_rounds.Seen);
        Assert.Equal([X.CanonicalName], round.FoldedTypes);
        Assert.Equal([Y.CanonicalName], round.KeptTypes);
        Assert.Equal((1, 3, 2, 1, 1, false, 1), Counts(round));
    }

    // One of which some comparisons stay is known as it is without the others, and one of which none stays compares nothing.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheBodiesWithComparisonsThatStayAreReported(bool stays)
    {
        var analysis = MethodAnalysis(1, Group(X), Group(Y));
        _groups.Answers[analysis.Method.CanonicalName] = new([analysis.TypeSwitchGroups[0]], stays ? [Y] : []);

        Folder().Fold(new Bodies().Request(Finished([], analysis)));

        Assert.Equal(stays ? [_bodies.Folded] : [], Assert.Single(_rounds.Seen).Compared);
    }

    [Fact]
    public void TheFoldedTypesComeInTheOrderOfTheirNames()
    {
        var analysis = MethodAnalysis(1, Group(Y), Group(X));
        _groups.Answers[analysis.Method.CanonicalName] = new([.. analysis.TypeSwitchGroups], []);

        Assert.Equal([X, Y], Folder().Fold(new Bodies().Request(Finished([], analysis))));
    }

    [Fact]
    public void ATableScanIsReported()
    {
        var analysis = MethodAnalysis(1, Group(X));
        var ledger = Finished([], analysis);
        ledger.Scan();
        ledger.Opening.Clear();

        Folder().Fold(new Bodies().Request(ledger));

        Assert.True(Assert.Single(_rounds.Seen).Scans);
    }

    [Fact]
    public void EachBuildIsCounted()
    {
        var folder = Folder();
        var ledger = Finished([], MethodAnalysis(1, Group(X)));

        folder.Fold(new Bodies().Request(ledger));
        folder.Fold(new Bodies().Request(ledger));

        Assert.Equal([1, 2], _rounds.Seen.Select(round => round.Round));
    }

    private TypeSwitchFolder Folder() => new(_verifier, _groups, _bodies, _rounds);

    // The round's counts (its type lists compare by reference).
    private static (int, int, int, int, int, bool, int) Counts(TypeSwitchFoldRound round) =>
        (round.Round, round.Sites, round.Methods, round.Folded, round.Kept, round.Scans, round.Rewritten);

    private sealed class Verifier : IKeptFoldVerifier
    {
        public int Calls { get; private set; }

        public List<TypeSwitchLedger> Ledgers { get; } = [];

        public List<ImmutableDictionary<string, CilMethodBody>?> Rewritten { get; } = [];

        public List<Dictionary<string, ImmutableArray<CliTypeIdentity>>> Folds { get; } = [];

        public void Verify(
            TypeSwitchLedger switches,
            ImmutableDictionary<string, CilMethodBody>? rewrittenBodies,
            IReadOnlyDictionary<string, ImmutableArray<CliTypeIdentity>> lastFolds)
        {
            Calls++;
            Ledgers.Add(switches);
            Rewritten.Add(rewrittenBodies);
            Folds.Add(new(lastFolds));
        }
    }

    private sealed class Groups : ITypeSwitchClosedGroupFinder
    {
        public Dictionary<string, ClosedTypeSwitchGroups> Answers { get; } = new(StringComparer.Ordinal);

        public ClosedTypeSwitchGroups Find(string method, TypeSwitchMethod comparisons, TypeSwitchLedger switches) =>
            Answers.TryGetValue(method, out var answer) ? answer : new([], []);
    }

    private sealed class BodyFolds : ITypeSwitchBodyFolder
    {
        public int Calls { get; private set; }

        public ManagedMethodBody? Source { get; private set; }

        public IReadOnlyList<TypeSwitchGroup>? Closed { get; private set; }

        public ManagedMethodBody Folded { get; } = MethodAnalysis(9, Group(Named("Folded"))).Body;

        public ManagedMethodBody Fold(ManagedMethodBody managed, IReadOnlyList<TypeSwitchGroup> closed)
        {
            Calls++;
            Source = managed;
            Closed = closed;
            return Folded;
        }
    }
}
