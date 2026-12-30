// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

public sealed class CallOpenerTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = ValidatedStacks.Create();
    private readonly CilMethodBody _body = Lined(new CilBuilder().Return(), 0);
    private readonly CilMethodBody _checked = Lined(new CilBuilder().Op(CilOperation.Nop).Return(), 0);
    private readonly CilMethodBody _opened = Lined(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Return(), 0);

    // The calls have moved behind the checks of their receivers.
    [Fact]
    public void TheCallsAreInlinedOnceTheirReceiversAreChecked()
    {
        var parts = new Parts(_checked, _opened);

        Assert.Same(_opened, Create(parts).Open(Root, _body, [0]));
        Assert.Equal((_body, _checked), (parts.Written, parts.Inlined));
        Assert.Equal([1], parts.Planned);
        Assert.Equal([0, 1], parts.Stacks.Order());
    }

    [Fact]
    public void ABodyTheInlinerLeavesIsNotOpened() => Assert.Null(Create(new Parts(_checked, _checked)).Open(Root, _body, [0]));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var parts = new Parts(_checked, _opened);

        Assert.Throws<ArgumentNullException>("receivers", () => new CallOpener(null!, parts, Graphs, Stacks));
        Assert.Throws<ArgumentNullException>("inliner", () => new CallOpener(parts, null!, Graphs, Stacks));
        Assert.Throws<ArgumentNullException>("graphs", () => new CallOpener(parts, parts, null!, Stacks));
        Assert.Throws<ArgumentNullException>("stacks", () => new CallOpener(parts, parts, Graphs, null!));
        Assert.Throws<ArgumentNullException>("method", () => Create(parts).Open(null!, _body, []));
        Assert.Throws<ArgumentNullException>("body", () => Create(parts).Open(Root, null!, []));
        Assert.Throws<ArgumentNullException>("calls", () => Create(parts).Open(Root, _body, null!));
    }

    private static CallOpener Create(Parts parts) => new(parts, parts, Graphs, Stacks);

    private sealed class Parts(CilMethodBody written, CilMethodBody opened) : IReceiverCheckWriter, IManagedMethodInliner
    {
        public CilMethodBody? Written { get; private set; }

        public CilMethodBody? Inlined { get; private set; }

        public IReadOnlySet<int> Planned { get; private set; } = ImmutableHashSet<int>.Empty;

        public IEnumerable<int> Stacks { get; private set; } = [];

        public CheckedCalls Write(CilMethodBody body, ImmutableHashSet<int> calls)
        {
            Written = body;
            return new(written, [.. calls.Select(static call => call + 1)]);
        }

        public CilMethodBody Inline(MethodInstanceModel caller, CilMethodBody body,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks, bool nested = false, bool smallOnly = false,
            IReadOnlySet<int>? planned = null)
        {
            (Inlined, Planned, Stacks) = (body, planned!, instructionEntryStacks.Keys);
            return opened;
        }
    }
}
