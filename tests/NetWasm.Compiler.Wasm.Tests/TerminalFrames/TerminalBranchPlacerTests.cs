// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.TerminalFrames;

public sealed class TerminalBranchPlacerTests
{
    private sealed class Parts(TerminalBranchPaths? paths, FramedSide? side)
        : ITerminalBranchPathReader, IFramedSideSelector, ITerminalFramePlanAssembler
    {
        public static readonly TerminalBranchValueFramePlan Plan =
            new(Owner(9), Sequence(), Sequence(), true, []);

        public (StructuredIf Branch, TerminalBranchPaths Paths, FramedSide Side, ImmutableHashSet<int> Scalars)? Assembled { get; private set; }

        public TerminalBranchPaths? Read(TerminalFrameFacts facts, StructuredIf branch, int at) => paths;

        public FramedSide? Select(TerminalFrameFacts facts, TerminalBranchPaths read) => side;

        public TerminalBranchValueFramePlan Assemble(StructuredIf branch, TerminalBranchPaths read, FramedSide chosen,
            ImmutableHashSet<int> scalars)
        {
            Assembled = (branch, read, chosen, scalars);
            return Plan;
        }
    }

    private static readonly TerminalBranchPaths Read = new(Set(), Set(), Set(), [], [], false, false, false);
    private static readonly StructuredIf Branch = If(2, Sequence(), Sequence());

    private static TerminalFrameFacts Of(StructuredRegion region) =>
        Facts(Method(Sequence(region), Block(1, Return())), [], layout: Layout(scalars: [3]));

    private static TerminalBranchValueFramePlan? Place(Parts parts, StructuredRegion region) =>
        new TerminalBranchPlacer(parts, parts, parts).Place(Of(region), 0);

    [Fact]
    public void AssemblesThePlanOfAnIfWithPathsAndASideToFrame()
    {
        var parts = new Parts(Read, new(true, false));

        Assert.Same(Parts.Plan, Place(parts, Branch));
        Assert.Equal((Branch, Read, new FramedSide(true, false)),
            (parts.Assembled!.Value.Branch, parts.Assembled.Value.Paths, parts.Assembled.Value.Side));
        Assert.Equal([3], parts.Assembled.Value.Scalars);
    }

    [Fact]
    public void PlacesNothingElse()
    {
        Assert.Null(Place(new(Read, new(true, false)), Code(1)));
        Assert.Null(Place(new(null, new(true, false)), Branch));
        Assert.Null(Place(new(Read, null), Branch));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var parts = new Parts(Read, null);
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchPlacer(null!, parts, parts));
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchPlacer(parts, null!, parts));
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchPlacer(parts, parts, null!));
    }
}
