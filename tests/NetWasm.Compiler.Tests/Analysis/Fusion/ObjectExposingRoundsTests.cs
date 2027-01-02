// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ObjectExposingRoundsTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private readonly Parts _parts = new();

    private CilMethodBody Inline(CilMethodBody body) =>
        new ObjectExposingRounds(_parts, _parts, Graphs, _parts).Inline(new(Root, _parts.Validate(Graphs.Build(body))));

    private static CilMethodBody Code() => Body(new CilBuilder().Return()) with { MethodInstance = Root };

    [Fact]
    public void ABodyThatExposesNothingIsLeft()
    {
        var body = Code();

        Assert.Same(body, Inline(body));
        Assert.Equal(["expose"], _parts.Steps);
    }

    // The rounds run on what each change gives, until there is none.
    [Fact]
    public void TheRoundsFollowEachChange()
    {
        _parts.Changes = 2;
        var body = Inline(Code());

        Assert.Equal(["expose", "rounds", "expose", "rounds", "expose"], _parts.Steps);
        Assert.Equal(8 + 2 * 11, body.MaxStack);
    }

    [Fact]
    public void ChangesWithoutEndStop()
    {
        _parts.Changes = int.MaxValue;
        Inline(Code());

        Assert.Equal(ObjectExposingRounds.MaximumRepeats * 2, _parts.Steps.Count);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ObjectExposingRounds(null!, _parts, Graphs, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectExposingRounds(_parts, null!, Graphs, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectExposingRounds(_parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectExposingRounds(_parts, _parts, Graphs, null!));
        Assert.Throws<ArgumentNullException>(() => new ObjectExposingRounds(_parts, _parts, Graphs, _parts).Inline(null!));
    }

    // Marks a body by its stack depth: 1 more for each change, 10 more for each round.
    private sealed class Parts : IInliningRounds, IMethodSpecializer, ITypedStackValidator
    {
        public List<string> Steps { get; } = [];

        public int Changes { get; set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Steps.Add("expose");
            return Changes-- > 0 ? body with { MaxStack = body.MaxStack + 1 } : body;
        }

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Steps.Add("rounds");
            return method.Body with { MaxStack = method.Body.MaxStack + 10 };
        }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) =>
            new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
    }
}
