// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

// Bodies told apart by their stack's size: each part puts its digit after those before it.
public sealed class LeftoverObjectRoundsTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = ValidatedStacks.Create();
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private readonly Parts _parts = new();

    private static ManagedMethodBody Given() =>
        new(Root, Stacks.Validate(Graphs.Build(Body(new CilBuilder().Return()) with { MethodInstance = Root, MaxStack = 1 })));

    private LeftoverObjectRounds Rounds(bool isFused = true) => new(_parts, _parts, _parts, Graphs, Stacks, isFused);

    [Fact]
    public void AReplacedBodyIsSettledAndFinished()
    {
        Assert.Equal(1234, Rounds().Inline(Given()).MaxStack);
        Assert.Equal(1234, Rounds(isFused: false).Inline(Given()).MaxStack);
    }

    // As the call of an empty array's enumerator, which nothing kept on another path any more.
    [Fact]
    public void WhatABodyWithNothingToReplaceShowsIsSettledToo()
    {
        _parts.Replaces = false;

        Assert.Equal(134, Rounds().Inline(Given()).MaxStack);
    }

    // Every body with a call opened or a path split would pay for it.
    [Fact]
    public void ABodyWithNothingToReplaceIsNotSettledWithoutAFusion()
    {
        _parts.Replaces = false;
        var method = Given();

        Assert.Same(method.Body, Rounds(isFused: false).Inline(method));
        Assert.False(_parts.Settled);
    }

    [Fact]
    public void ABodyWithNothingToReplaceOrSettleIsTheSame()
    {
        _parts.Replaces = false;
        _parts.Settles = false;
        var method = Given();

        Assert.Same(method.Body, Rounds().Inline(method));
        Assert.False(_parts.Finished);
    }

    [Fact]
    public void ABodyThatDoesNotFitIsLeftAsItWas()
    {
        _parts.Fits = false;
        var method = Given();

        Assert.Same(method.Body, Rounds().Inline(method));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>("objects", () => new LeftoverObjectRounds(null!, _parts, _parts, Graphs, Stacks, true));
        Assert.Throws<ArgumentNullException>("settling", () => new LeftoverObjectRounds(_parts, null!, _parts, Graphs, Stacks, true));
        Assert.Throws<ArgumentNullException>("finisher", () => new LeftoverObjectRounds(_parts, _parts, null!, Graphs, Stacks, true));
        Assert.Throws<ArgumentNullException>("graphs", () => new LeftoverObjectRounds(_parts, _parts, _parts, null!, Stacks, true));
        Assert.Throws<ArgumentNullException>("stacks", () => new LeftoverObjectRounds(_parts, _parts, _parts, Graphs, null!, true));
        Assert.Throws<ArgumentNullException>("method", () => Rounds().Inline(null!));
    }

    private sealed class Parts : INonEscapingAllocationReplacer, IInliningRounds, IFusedBodyFinisher
    {
        public bool Replaces { get; set; } = true;

        public bool Fits { get; set; } = true;

        public bool Settles { get; set; } = true;

        public bool Settled { get; private set; }

        public bool Finished { get; private set; }

        private static CilMethodBody Marked(CilMethodBody body, int digit) => body with { MaxStack = body.MaxStack * 10 + digit };

        public CilMethodBody Rewrite(CilMethodBody body) => Replaces ? Marked(body, 2) : body;

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Assert.Same(Root, method.Method);
            Settled = true;
            return Settles ? Marked(method.Body, 3) : method.Body;
        }

        public CilMethodBody? Finish(CilMethodBody body, int broughtIn, CilMethodBody unfused)
        {
            Assert.Equal((0, 1), (broughtIn, unfused.MaxStack));
            Finished = true;
            return Fits ? Marked(body, 4) : null;
        }
    }
}
