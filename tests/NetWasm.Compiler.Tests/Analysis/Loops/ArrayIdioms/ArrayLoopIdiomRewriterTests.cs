// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class ArrayLoopIdiomRewriterTests
{
    private readonly FakeLengths _lengths = new();
    private readonly FakeTargets _targets = new();
    private readonly FakeEntries _entries = new();
    private readonly FakeMatcher _matcher = new();
    private readonly FakeReplacements _replacements = new();

    private ArrayLoopIdiomRewriter Rewriter(bool enabled = true) =>
        new(_lengths, _targets, _entries, _matcher, _replacements, enabled);

    [Fact]
    public void LeavesABodyAsItIsWhenDisabled()
    {
        var body = Body(FillLoop());

        Assert.Same(body, Rewriter(enabled: false).Rewrite(body));
        Assert.Empty(_matcher.Asked);
    }

    [Fact]
    public void LeavesABodyThatStoresNoElement()
    {
        var body = Body(Numbered(Target(CilOperation.Branch, 1), Local(CilOperation.LoadLocal, 0)));

        Assert.Same(body, Rewriter().Rewrite(body));
        Assert.Empty(_matcher.Asked);
    }

    // Only a jump forward to an instruction of the body can enter a loop's test.
    [Fact]
    public void AsksTheMatcherOnlyAboutAJumpForwardToATest()
    {
        var body = Body(Numbered(
            Target(CilOperation.Branch, 0), Target(CilOperation.Branch, 99), Target(CilOperation.BranchIfTrue, 4),
            At(0, CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(I4)), Target(CilOperation.Branch, 5),
            At(0, CilOperation.Return)));

        Assert.Same(body, Rewriter().Rewrite(body));
        Assert.Equal((4, 5), Assert.Single(_matcher.Asked));
    }

    [Fact]
    public void ReplacesTheLoopsInstructionsAndGivesTheCallItsStack()
    {
        var body = Body(FillLoop());
        _matcher.Result = new IdiomCall([], [], FillBranch);
        _replacements.Result = [new LoopReplacement(FillJump, [Constant(1), Constant(2)]), new LoopReplacement(FillStore, [])];

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(body.Instructions.Length, rewritten.Instructions.Length);
        Assert.Equal(
            [Shape(Constant(1)), Shape(Constant(2))], Shapes(rewritten.Instructions.Skip(FillJump).Take(2)));
        Assert.DoesNotContain(rewritten.Instructions, instruction => instruction.Operation == CilOperation.StoreArrayElement);
        Assert.Equal(body.MaxStack + 4, rewritten.MaxStack);
        Assert.Equal((FillJump, FillCondition), Assert.Single(_replacements.Built));
        Assert.Equal((FillJump, FillCondition), Assert.Single(_matcher.Asked));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomRewriter(null!, _targets, _entries, _matcher, _replacements, true));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomRewriter(_lengths, null!, _entries, _matcher, _replacements, true));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomRewriter(_lengths, _targets, null!, _matcher, _replacements, true));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomRewriter(_lengths, _targets, _entries, null!, _replacements, true));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopIdiomRewriter(_lengths, _targets, _entries, _matcher, null!, true));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private sealed class FakeLengths : IKnownArrayLengthFinder
    {
        public IReadOnlyDictionary<int, int> Find(CilMethodBody body) => new Dictionary<int, int>();
    }

    private sealed class FakeTargets : IBranchTargetFinder
    {
        public IReadOnlySet<int> Find(ImmutableArray<CilInstruction> instructions) => new HashSet<int>();
    }

    private sealed class FakeEntries : IBranchOperandCounter
    {
        public IReadOnlyDictionary<int, int> Count(ImmutableArray<CilInstruction> instructions) => new Dictionary<int, int>();
    }

    private sealed class FakeMatcher : IArrayLoopIdiomMatcher
    {
        public IdiomCall? Result { get; set; }

        public List<(int Jump, int Condition)> Asked { get; } = [];

        public IdiomCall? Match(ImmutableArray<CilInstruction> instructions, int jump, int condition, LoopFacts facts)
        {
            Asked.Add((jump, condition));
            return Result;
        }
    }

    private sealed class FakeReplacements : ILoopReplacementBuilder
    {
        public IReadOnlyList<LoopReplacement> Result { get; set; } = [];

        public List<(int Jump, int Condition)> Built { get; } = [];

        public IReadOnlyList<LoopReplacement> Build(
            ImmutableArray<CilInstruction> instructions,
            IReadOnlyDictionary<int, int> entries,
            int jump,
            int condition,
            IdiomCall call)
        {
            Built.Add((jump, condition));
            return Result;
        }
    }
}
