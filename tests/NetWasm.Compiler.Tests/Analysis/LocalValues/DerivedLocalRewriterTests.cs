// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static Fusion.ShownBodies;
using static LocalValueFixtures;

public sealed class DerivedLocalRewriterTests
{
    private static readonly CilMethodBody Body = Ints(new IntegerCode().Load(0).Load(1).Op(CilOperation.Add).Load(2).Op(CilOperation.Add).Op(CilOperation.Return));

    [Fact]
    public void ReadsALocalAsWhatGivesIt()
    {
        var rewritten = new DerivedLocalRewriter(Methods, new Rounds(new Dictionary<int, DerivedLoad> { [0] = new(3, 0), [1] = new(3, 5), [3] = new(null, 7) }), []).Rewrite(Body);

        Assert.Equal("LoadLocal:3 LoadLocal:3 LoadInt32 Add Add LoadInt32 Add Return", Show(rewritten));
        Assert.Equal([5, 7], rewritten.Instructions.Select(static instruction => instruction.Operand).OfType<CilOperand.ConstantI4>().Select(static constant => constant.Value));
        IntegerCode.Validate(rewritten);
    }

    // The number is pushed on top of what else is there, in a method that had no room for more.
    [Fact]
    public void AnAdditionTakesRoomOnTheStack()
    {
        var tight = Body with { MaxStack = 2 };
        var added = new DerivedLocalRewriter(Methods, new Rounds(new Dictionary<int, DerivedLoad> { [1] = new(3, 5) }), []).Rewrite(tight);
        var renamed = new DerivedLocalRewriter(Methods, new Rounds(new Dictionary<int, DerivedLoad> { [0] = new(3, 0), [1] = new(null, 5) }), []).Rewrite(tight);

        Assert.Equal((3, 2), (added.MaxStack, renamed.MaxStack));
        IntegerCode.Validate(added);
        IntegerCode.Validate(renamed);
    }

    // What one round leaves unread is gone before the next looks.
    [Fact]
    public void RemovesUnreadCodeAfterEachRound()
    {
        var log = new List<string>();
        var rounds = new Rounds(new Dictionary<int, DerivedLoad> { [0] = new(3, 0) }, new Dictionary<int, DerivedLoad> { [1] = new(3, 0) }) { Log = log };

        new DerivedLocalRewriter(Methods, rounds, [new Logged("stores", log), new Logged("values", log)]).Rewrite(Body);

        Assert.Equal(["find", "stores", "values", "find", "stores", "values", "find"], log);
    }

    [Fact]
    public void ABodyWithNoneComesBackAsItWas()
    {
        var log = new List<string>();

        Assert.Same(Body, new DerivedLocalRewriter(Methods, new Rounds(), [new Logged("stores", log)]).Rewrite(Body));
        Assert.Empty(log);
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>("body", () => new DerivedLocalRewriter(Methods, new Rounds(), []).Rewrite(null!));

    private sealed class Rounds(params Dictionary<int, DerivedLoad>[] rounds) : IDerivedLocalFinder
    {
        private int _next;

        public List<string>? Log { get; init; }

        public IReadOnlyDictionary<int, DerivedLoad> Find(LocalMethod method)
        {
            Log?.Add("find");
            return _next < rounds.Length ? rounds[_next++] : new Dictionary<int, DerivedLoad>();
        }
    }

    private sealed class Logged(string name, List<string> log) : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body)
        {
            log.Add(name);
            return body;
        }
    }
}
