// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class OrphanedLeaveRewriterTests
{
    private static readonly CilBodyLabel[] Labels = [.. Enumerable.Range(0, 5).Select(_ => new CilBodyLabel())];

    // try 0-1, filter 1-2, handler 2-3: every leave in them stays, the one after them does not.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALeaveNoRegionHoldsBecomesABranch(bool filter)
    {
        List<CilBodyElement> elements = [];
        foreach (var label in Labels)
        {
            elements.Add(new CilBodyElement.Mark(label));
            elements.Add(new CilBodyElement.Branch(CilOperation.Leave, Labels[4]) { Source = 7 });
            elements.Add(new CilBodyElement.Branch(CilOperation.BranchIfTrue, Labels[4]));
        }
        var region = new CilBodyRegion(CilExceptionRegionKind.Filter, Labels[0], Labels[1], Labels[2], Labels[3])
        {
            FilterStart = filter ? Labels[1] : null,
        };

        new OrphanedLeaveRewriter().Rewrite(elements, [region]);

        Assert.Equal([CilOperation.Leave, filter ? CilOperation.Leave : CilOperation.Branch, CilOperation.Leave, CilOperation.Branch, CilOperation.Branch],
            elements.OfType<CilBodyElement.Branch>().Where(branch => branch.Source == 7).Select(branch => branch.Operation));
        Assert.Equal(5, elements.OfType<CilBodyElement.Branch>().Count(branch => branch.Operation == CilOperation.BranchIfTrue));
    }

    [Fact]
    public void ElementsAreRequired() =>
        Assert.Throws<ArgumentNullException>("elements", () => new OrphanedLeaveRewriter().Rewrite(null!, []));
}
