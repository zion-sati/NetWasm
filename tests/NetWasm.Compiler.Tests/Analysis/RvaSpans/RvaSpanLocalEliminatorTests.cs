// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.RvaSpans;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.RvaSpans.RvaSpanFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RvaSpans;

// The steps of the rewrite in their order, each stopping the rest when it finds nothing, over fakes of each.
public sealed class RvaSpanLocalEliminatorTests
{
    private readonly List<string> _calls = [];
    private readonly Entries _entries;
    private readonly Definitions _definitions;
    private readonly Uses _uses;
    private readonly Prover _prover;
    private readonly Rewriter _rewriter;
    private readonly CilMethodBody _body = Body(code => code.AssignSpan().ReadSpanLength().Return());

    public RvaSpanLocalEliminatorTests()
    {
        _entries = new(_calls);
        _definitions = new(_calls);
        _uses = new(_calls);
        _prover = new(_calls);
        _rewriter = new(_calls, _body);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new RvaSpanLocalEliminator(null!, _definitions, _uses, _prover, _rewriter, true));
        Assert.Throws<ArgumentNullException>(() => new RvaSpanLocalEliminator(_entries, null!, _uses, _prover, _rewriter, true));
        Assert.Throws<ArgumentNullException>(() => new RvaSpanLocalEliminator(_entries, _definitions, null!, _prover, _rewriter, true));
        Assert.Throws<ArgumentNullException>(() => new RvaSpanLocalEliminator(_entries, _definitions, _uses, null!, _rewriter, true));
        Assert.Throws<ArgumentNullException>(() => new RvaSpanLocalEliminator(_entries, _definitions, _uses, _prover, null!, true));
        Assert.Throws<ArgumentNullException>(() => Eliminator(true).Rewrite(null!));
    }

    [Fact]
    public void ADisabledEliminatorLeavesTheBodyAloneAndAsksNothing()
    {
        Assert.Same(_body, Eliminator(false).Rewrite(_body));
        Assert.Empty(_calls);
    }

    [Fact]
    public void NoDefinitionStopsBeforeTheUses()
    {
        Assert.Same(_body, Eliminator(true).Rewrite(_body));
        Assert.Equal(["entries", "definitions"], _calls);
    }

    [Fact]
    public void NoCandidateLeftAfterTheUsesStopsBeforeTheProof()
    {
        _definitions.Found = new Dictionary<int, RvaSpanDefinition> { [0] = new(0, 1, Data) };

        Assert.Same(_body, Eliminator(true).Rewrite(_body));
        Assert.Equal(["entries", "definitions", "uses"], _calls);
    }

    [Fact]
    public void TheEntriesTheDefinitionsTheCandidatesAndTheProofFlowIntoTheRewrite()
    {
        var definitions = new Dictionary<int, RvaSpanDefinition> { [0] = new(0, 1, Data) };
        var candidates = Candidates((0, new(0, 1, Data), [2]));
        var proven = Candidates((0, new(0, 1, Data), [2]));
        _definitions.Found = definitions;
        _uses.Found = candidates;
        _prover.Proven = proven;

        var result = Eliminator(true).Rewrite(_body);

        Assert.Equal(["entries", "definitions", "uses", "prove", "rewrite"], _calls);
        Assert.Same(_rewriter.Result, result);
        Assert.Same(_entries.Offsets, _definitions.SeenEntries);
        Assert.Same(_entries.Offsets, _uses.SeenEntries);
        Assert.Same(definitions, _uses.SeenDefinitions);
        Assert.Same(candidates, _prover.SeenCandidates);
        Assert.Same(proven, _rewriter.SeenCandidates);
        Assert.Same(_body, _rewriter.SeenBody);
    }

    private RvaSpanLocalEliminator Eliminator(bool enabled) => new(_entries, _definitions, _uses, _prover, _rewriter, enabled);

    private sealed class Entries(List<string> calls) : IControlTargetFinder
    {
        public IReadOnlySet<int> Offsets { get; } = new HashSet<int> { 7 };

        public IReadOnlySet<int> Find(CilMethodBody body)
        {
            calls.Add("entries");
            return Offsets;
        }
    }

    private sealed class Definitions(List<string> calls) : IRvaSpanDefinitionFinder
    {
        public IReadOnlyDictionary<int, RvaSpanDefinition> Found { get; set; } = new Dictionary<int, RvaSpanDefinition>();

        public IReadOnlySet<int>? SeenEntries { get; private set; }

        public IReadOnlyDictionary<int, RvaSpanDefinition> Find(CilMethodBody body, IReadOnlySet<int> entries)
        {
            calls.Add("definitions");
            SeenEntries = entries;
            return Found;
        }
    }

    private sealed class Uses(List<string> calls) : IRvaSpanUseFinder
    {
        public RvaSpanCandidates Found { get; set; } = Candidates();

        public IReadOnlySet<int>? SeenEntries { get; private set; }

        public IReadOnlyDictionary<int, RvaSpanDefinition>? SeenDefinitions { get; private set; }

        public RvaSpanCandidates Find(CilMethodBody body, IReadOnlySet<int> entries, IReadOnlyDictionary<int, RvaSpanDefinition> definitions)
        {
            calls.Add("uses");
            SeenEntries = entries;
            SeenDefinitions = definitions;
            return Found;
        }
    }

    private sealed class Prover(List<string> calls) : IRvaSpanDominanceProver
    {
        public RvaSpanCandidates Proven { get; set; } = Candidates();

        public RvaSpanCandidates? SeenCandidates { get; private set; }

        public RvaSpanCandidates Prove(CilMethodBody body, RvaSpanCandidates candidates)
        {
            calls.Add("prove");
            SeenCandidates = candidates;
            return Proven;
        }
    }

    private sealed class Rewriter(List<string> calls, CilMethodBody original) : IRvaSpanRewriter
    {
        public CilMethodBody Result { get; } = original with { Instructions = [] };

        public RvaSpanCandidates? SeenCandidates { get; private set; }

        public CilMethodBody? SeenBody { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body, RvaSpanCandidates candidates)
        {
            calls.Add("rewrite");
            SeenBody = body;
            SeenCandidates = candidates;
            return Result;
        }
    }
}
