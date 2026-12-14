// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class TypeSwitchFolderTests
{
    private static readonly CliTypeIdentity X = Named("X");
    private static readonly CliTypeIdentity Y = Named("Y");

    [Theory]
    [InlineData(CilOperation.BranchIfFalse)]
    [InlineData(CilOperation.BranchIfTrue)]
    public void AComparisonThatNeverOpenedAnswersFalseAndItsEqualArmIsErased(CilOperation test)
    {
        var analysis = Analyzed(1, Switch(X, test), site => [Closed(site)]);
        var ledger = Finished([], analysis);
        var bodies = new Bodies();
        var rounds = new Rounds();

        var folded = Folder(rounds).Fold(bodies.Request(ledger));

        Assert.Equal([X], folded);
        var body = bodies.Methods[analysis.Method.Definition.Key].Body;
        Assert.Equal(Enumerable.Range(0, 9), body.Instructions.Select(instruction => instruction.Offset));
        Assert.Equal(
            test == CilOperation.BranchIfFalse
                ? [CilOperation.LoadArgument, CilOperation.Pop, CilOperation.Nop, CilOperation.Nop, CilOperation.Branch,
                    CilOperation.Nop, CilOperation.Return, CilOperation.LoadInt32, CilOperation.Return]
                : [CilOperation.LoadArgument, CilOperation.Pop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop,
                    CilOperation.LoadInt32, CilOperation.Return, CilOperation.Nop, CilOperation.Return],
            body.Instructions.Select(instruction => instruction.Operation));
        Assert.DoesNotContain(body.Instructions, instruction => instruction.Operand is CilOperand.ConstantI4 { Value: 1 });
        Assert.Contains(body.Instructions, instruction => instruction.Operand is CilOperand.ConstantI4 { Value: -1 });
        Assert.Empty(bodies.Constructed);
        var round = Assert.Single(rounds.Seen);
        Assert.Equal((1, 1, 1, 1, 0, false, 1), Counts(round));
        Assert.Equal([X.CanonicalName], round.FoldedTypes);
        Assert.Empty(round.KeptTypes);
    }

    [Fact]
    public void AnOpenedComparisonKeepsItsBodyAndIsCountedAsKept()
    {
        var analysis = Analyzed(1, Switch(X, CilOperation.BranchIfFalse), site => [Closed(site)]);
        var ledger = Finished([X], analysis);
        Open(ledger, analysis, 0);
        var bodies = new Bodies();
        var rounds = new Rounds();

        Assert.Empty(Folder(rounds).Fold(bodies.Request(ledger)));

        Assert.Empty(bodies.Methods);
        var round = Assert.Single(rounds.Seen);
        Assert.Equal((1, 1, 1, 0, 1, false, 0), Counts(round));
        Assert.Equal([X.CanonicalName], round.KeptTypes);
    }

    [Fact]
    public void AGroupInsideOneThatNeverOpenedGoesWithIt()
    {
        // The inner comparison's type can be made, but the code holding it is erased with the outer arm.
        var analysis = Analyzed(1, Switch(X, CilOperation.BranchIfFalse), site => [Closed(site), Group(Y, parent: 0)]);
        var ledger = Finished([Y], analysis);
        var rounds = new Rounds();

        Assert.Equal([X], Folder(rounds).Fold(new Bodies().Request(ledger)));

        var round = Assert.Single(rounds.Seen);
        Assert.Equal(2, round.Sites);
        Assert.Equal([X.CanonicalName], round.FoldedTypes);
    }

    [Fact]
    public void AConstructedMethodsFoldedBodyReplacesItsConstructedBody()
    {
        var generic = Method("Fixture.Owner", "Resolve1", 1);
        var method = new MethodInstanceModel(generic.Definition, generic.DeclaringType, [Y], generic.Signature);
        var analysis = Analyzed(method, Switch(X, CilOperation.BranchIfFalse), site => [Closed(site)]);
        var bodies = new Bodies();

        Folder(new Rounds()).Fold(bodies.Request(Finished([], analysis)));

        Assert.Empty(bodies.Methods);
        Assert.Equal(CilOperation.Branch, bodies.Constructed[method.CanonicalName].Body.Instructions[4].Operation);
    }

    [Fact]
    public void AScanOfTheTypeTableKeepsEveryComparison()
    {
        var analysis = Analyzed(1, Switch(X, CilOperation.BranchIfFalse), site => [Closed(site)]);
        var ledger = Finished([], analysis);
        ledger.Scan();
        ledger.Opening.Clear();
        Open(ledger, analysis, 0);
        var rounds = new Rounds();

        Assert.Empty(Folder(rounds).Fold(new Bodies().Request(ledger)));

        Assert.True(Assert.Single(rounds.Seen).Scans);
    }

    [Fact]
    public void AClosureWithComparisonsThatCanStillOpenFails()
    {
        var ledger = new TypeSwitchLedger();
        ledger.File(Analyzed(1, Switch(X, CilOperation.BranchIfFalse), site => [Closed(site)]));

        var failure = Assert.Throws<InvalidOperationException>(() => Folder(new Rounds()).Fold(new Bodies().Request(ledger)));

        Assert.Contains("can still open", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AComparisonThatNeverOpenedThoughItsTypeCanBeMadeFails()
    {
        var analysis = Analyzed(1, Switch(X, CilOperation.BranchIfFalse), site => [Closed(site)]);
        var ledger = Finished([X], analysis);

        var failure = Assert.Throws<InvalidOperationException>(() => Folder(new Rounds()).Fold(new Bodies().Request(ledger)));

        Assert.Contains("never opened, though the program can make the type", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TwoComparisonsThatRewriteOneInstructionFail()
    {
        var analysis = Analyzed(1, Switch(X, CilOperation.BranchIfFalse), site => [Closed(site), Closed(site)]);

        var failure = Assert.Throws<InvalidOperationException>(() =>
            Folder(new Rounds()).Fold(new Bodies().Request(Finished([], analysis))));

        Assert.Contains("rewrite instruction 1", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABranchOnAnAnswerThatIsNotAConstantFails()
    {
        var analysis = Analyzed(1, Switch(X, CilOperation.BranchIfFalse), site =>
            [Closed(site with { Unequal = site.Unequal.SetItem(2, site.Unequal[2] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }) })]);

        var failure = Assert.Throws<InvalidOperationException>(() =>
            Folder(new Rounds()).Fold(new Bodies().Request(Finished([], analysis))));

        Assert.Contains("tested at index 4 answers no constant", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABodyAReductionRewroteAfterItsFoldKeepsTheFoldAndFailsOnceTheTypeCanBeMade()
    {
        var analysis = Analyzed(1, Switch(X, CilOperation.BranchIfFalse), site => [Closed(site)]);
        var name = analysis.Method.CanonicalName;
        var folder = Folder(new Rounds());
        folder.Fold(new Bodies().Request(Finished([], analysis)));

        // The next build analyzes the body a reduction rewrote from the folded one: it keeps the fold while the type
        // cannot be made, and a later build that can make it fails.
        var rewritten = ImmutableDictionary<string, CilMethodBody>.Empty.Add(name, analysis.Body.Body with { });
        folder.Fold(new Bodies().Request(Made(Y), rewritten));
        var failure = Assert.Throws<CompilerException>(() => folder.Fold(new Bodies().Request(Made(X), rewritten)));

        Assert.Equal(DiagnosticCode.CompilerInvariant, failure.Diagnostic.Code);
        Assert.Contains($"rewrote {name} after a comparison in it with typeof({X.CanonicalName}) was folded",
            failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABodyRewrittenBeforeTheBuildThatFoldedItKeepsNothing()
    {
        // The build folded the rewritten body itself, so the next build, given the same body, decides it again.
        var analysis = Analyzed(1, Switch(X, CilOperation.BranchIfFalse), site => [Closed(site)]);
        var rewritten = ImmutableDictionary<string, CilMethodBody>.Empty.Add(analysis.Method.CanonicalName, analysis.Body.Body);
        var folder = Folder(new Rounds());
        folder.Fold(new Bodies().Request(Finished([], analysis), rewritten));

        folder.Fold(new Bodies().Request(Made(X), rewritten));
        folder.Fold(new Bodies().Request(Made(X)));
        Assert.Equal([X], folder.Fold(new Bodies().Request(Finished([], analysis))));
    }

    // A beq or bne.un decides itself, and an answer no brtrue or brfalse tests is only answered: the fold rewrites the
    // comparison alone, as TypeComparisonSite.Unequal gives it.
    [Theory]
    [InlineData("beq")]
    [InlineData("bne.un")]
    [InlineData("ceq")]
    [InlineData("ceq; ldc.i4.0; ceq")]
    public void AComparisonDecidedByItsOwnBranchOrByNoneIsAnsweredInPlace(string shape)
    {
        CilInstruction[] compared =
        [
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(X)),
            Instruction(2, CilOperation.MaterializeType),
        ];
        (CilMethodBody Body, CilOperation[] Expected) cell = shape switch
        {
            "beq" => (Body([.. compared,
                    Instruction(3, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(6)),
                    Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)),
                    Instruction(5, CilOperation.Return),
                    Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                    Instruction(7, CilOperation.Return)]),
                [CilOperation.LoadArgument, CilOperation.Pop, CilOperation.Nop, CilOperation.Nop, CilOperation.LoadInt32,
                    CilOperation.Return, CilOperation.Nop, CilOperation.Return]),
            "bne.un" => (Body([.. compared,
                    Instruction(3, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(6)),
                    Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                    Instruction(5, CilOperation.Return),
                    Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)),
                    Instruction(7, CilOperation.Return)]),
                [CilOperation.LoadArgument, CilOperation.Pop, CilOperation.Nop, CilOperation.Branch, CilOperation.Nop,
                    CilOperation.Return, CilOperation.LoadInt32, CilOperation.Return]),
            "ceq" => (Body([.. compared,
                    Instruction(3, CilOperation.CompareEqual),
                    Instruction(4, CilOperation.Return)]),
                [CilOperation.LoadArgument, CilOperation.Pop, CilOperation.Nop, CilOperation.LoadInt32, CilOperation.Return]),
            _ => (Body([.. compared,
                    Instruction(3, CilOperation.CompareEqual),
                    Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                    Instruction(5, CilOperation.CompareEqual),
                    Instruction(6, CilOperation.Return)]),
                [CilOperation.LoadArgument, CilOperation.Pop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop,
                    CilOperation.LoadInt32, CilOperation.Return]),
        };
        var analysis = Analyzed(1, cell.Body, site => [Closed(site)]);
        var bodies = new Bodies();

        Assert.Equal([X], Folder(new Rounds()).Fold(bodies.Request(Finished([], analysis))));

        var folded = bodies.Methods[analysis.Method.Definition.Key].Body;
        Assert.Equal(cell.Expected, folded.Instructions.Select(instruction => instruction.Operation));
        int[] answer = shape switch { "ceq" => [0], "ceq; ldc.i4.0; ceq" => [1], _ => [-1] };
        Assert.Equal(answer, folded.Instructions.Where(instruction => instruction.Operation == CilOperation.LoadInt32)
            .Select(instruction => ((CilOperand.ConstantI4)instruction.Operand).Value));
    }

    // The fold keeps every instruction's offset, so the proofs that describe the body it folded describe the folded body,
    // and a proof of other instructions stays as it was.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheFoldCarriesTheBodysProofs(bool current)
    {
        var body = Switch(X, CilOperation.BranchIfFalse);
        var described = current ? body.Instructions : [.. body.Instructions];
        var bounds = new ArrayBoundsProof(described, [], [], []);
        var checks = new IntegerCheckProof(described, [], []);
        var analysis = Analyzed(1, body with { ArrayBoundsProof = bounds, IntegerCheckProof = checks }, site => [Closed(site)]);
        var bodies = new Bodies();

        Folder(new Rounds()).Fold(bodies.Request(Finished([], analysis)));

        var folded = bodies.Methods[analysis.Method.Definition.Key].Body;
        if (current)
        {
            Assert.True(folded.ArrayBoundsProof!.Instructions == folded.Instructions);
            Assert.True(folded.IntegerCheckProof!.Instructions == folded.Instructions);
        }
        else
        {
            Assert.Same(bounds, folded.ArrayBoundsProof);
            Assert.Same(checks, folded.IntegerCheckProof);
        }
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = Stacks();

        Assert.Throws<ArgumentNullException>(() => new TypeSwitchFolder(null!, stacks, new Rounds()));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchFolder(graphs, null!, new Rounds()));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchFolder(graphs, stacks, null!));
        Assert.Throws<ArgumentNullException>(() => Folder(new Rounds()).Fold(null!));
    }

    // Resolve(Type t) => t == typeof(type) ? 1 : -1, the answer tested by brfalse (the equal arm first) or brtrue (the
    // equal arm after the jump).
    private static CilMethodBody Switch(CliTypeIdentity type, CilOperation test)
    {
        var equalFirst = test == CilOperation.BranchIfFalse;
        return Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type)),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.CompareEqual),
            Instruction(4, test, new CilOperand.BranchTarget(7)),
            Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(equalFirst ? 1 : -1)),
            Instruction(6, CilOperation.Return),
            Instruction(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(equalFirst ? -1 : 1)),
            Instruction(8, CilOperation.Return));
    }

    // The round's counts (its type lists compare by reference).
    private static (int, int, int, int, int, bool, int) Counts(TypeSwitchFoldRound round) =>
        (round.Round, round.Sites, round.Methods, round.Folded, round.Kept, round.Scans, round.Rewritten);

    private static TypeSwitchGroup Closed(TypeComparisonSite site) => new(site, -1, Facts(), [], []);

    private static ReachableMethodAnalysis Analyzed(int token, CilMethodBody body,
        Func<TypeComparisonSite, TypeSwitchGroup[]> groups) =>
        Analyzed(Method("Fixture.Owner", "Resolve" + token, token), body, groups);

    // The method's analysis with the groups made from the comparison its body holds.
    private static ReachableMethodAnalysis Analyzed(MethodInstanceModel method, CilMethodBody body,
        Func<TypeComparisonSite, TypeSwitchGroup[]> groups)
    {
        var site = Assert.Single(TypeComparisonSiteFinderTests.Finder().Find(body));
        return new(method, Managed(method, body), [], [], Facts()) { ReachableRegions = [], TypeSwitchGroups = [.. groups(site)] };
    }

    // A finished closure's ledger: the analyses filed, the types made, and the seen types planned.
    private static TypeSwitchLedger Finished(CliTypeIdentity[] made, params ReachableMethodAnalysis[] analyses)
    {
        var ledger = new TypeSwitchLedger();
        foreach (var analysis in analyses) ledger.File(analysis);
        foreach (var type in made) ledger.See(type);
        ledger.Plan(new TypeSwitchLedgerTests.Planner(), default);
        ledger.Opening.Clear();
        return ledger;
    }

    // A later build's ledger in which the type can be made and nothing waits.
    private static TypeSwitchLedger Made(CliTypeIdentity type)
    {
        var ledger = new TypeSwitchLedger();
        ledger.See(type);
        return ledger;
    }

    // The group opened, as TypeSwitchOpenings leaves it.
    private static void Open(TypeSwitchLedger ledger, ReachableMethodAnalysis analysis, int group) =>
        ledger.Open(ledger.Methods[analysis.Method.CanonicalName], group);

    private static ITypedStackValidator Stacks()
    {
        var program = new MethodFacts();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    private static TypeSwitchFolder Folder(Rounds rounds) =>
        new(new ControlFlowGraphBuilderFactory().Create(), Stacks(), rounds);

    private sealed class Bodies
    {
        internal Dictionary<EntityKey, ManagedMethodBody> Methods { get; } = [];

        internal Dictionary<string, ManagedMethodBody> Constructed { get; } = new(StringComparer.Ordinal);

        internal TypeSwitchFoldRequest Request(TypeSwitchLedger ledger,
            ImmutableDictionary<string, CilMethodBody>? rewritten = null) =>
            new(ledger, default, Methods, Constructed, rewritten);
    }

    private sealed class Rounds : ITypeSwitchFoldObserver
    {
        internal List<TypeSwitchFoldRound> Seen { get; } = [];

        public void Observe(TypeSwitchFoldRound round) => Seen.Add(round);
    }
}
