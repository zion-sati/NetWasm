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

    private LeftoverObjectRounds Rounds() => new(_parts, _parts, _parts, Graphs, Stacks);

    [Fact]
    public void AReplacedBodyIsSettledAndFinished() => Assert.Equal(1234, Rounds().Inline(Given()).MaxStack);

    [Fact]
    public void ABodyWithNothingToReplaceIsTheSame()
    {
        _parts.Replaces = false;
        var method = Given();

        Assert.Same(method.Body, Rounds().Inline(method));
        Assert.False(_parts.Settled);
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
        Assert.Throws<ArgumentNullException>("objects", () => new LeftoverObjectRounds(null!, _parts, _parts, Graphs, Stacks));
        Assert.Throws<ArgumentNullException>("settling", () => new LeftoverObjectRounds(_parts, null!, _parts, Graphs, Stacks));
        Assert.Throws<ArgumentNullException>("finisher", () => new LeftoverObjectRounds(_parts, _parts, null!, Graphs, Stacks));
        Assert.Throws<ArgumentNullException>("graphs", () => new LeftoverObjectRounds(_parts, _parts, _parts, null!, Stacks));
        Assert.Throws<ArgumentNullException>("stacks", () => new LeftoverObjectRounds(_parts, _parts, _parts, Graphs, null!));
        Assert.Throws<ArgumentNullException>("method", () => Rounds().Inline(null!));
    }

    private sealed class Parts : INonEscapingAllocationReplacer, IInliningRounds, IFusedBodyFinisher
    {
        public bool Replaces { get; set; } = true;

        public bool Fits { get; set; } = true;

        public bool Settled { get; private set; }

        private static CilMethodBody Marked(CilMethodBody body, int digit) => body with { MaxStack = body.MaxStack * 10 + digit };

        public CilMethodBody Rewrite(CilMethodBody body) => Replaces ? Marked(body, 2) : body;

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Assert.Same(Root, method.Method);
            Settled = true;
            return Marked(method.Body, 3);
        }

        public CilMethodBody? Finish(CilMethodBody body, int broughtIn, CilMethodBody unfused)
        {
            Assert.Equal((0, 1), (broughtIn, unfused.MaxStack));
            return Fits ? Marked(body, 4) : null;
        }
    }
}
