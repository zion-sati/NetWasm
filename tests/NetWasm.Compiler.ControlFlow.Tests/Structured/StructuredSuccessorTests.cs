// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using New = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// Where a successor leads: through starts found later, a dispatcher's counter and its exits.
public sealed class StructuredSuccessorTests
{
    private static readonly New.StructuredBlockId Block = new(4);

    [Fact]
    public void StartsLeadToTheirTargetsAndAStartNeverFoundLeadsNowhere()
    {
        var inner = new New.PendingStructuredSuccessor { Target = new New.BlockStructuredSuccessor(Block) };
        var outer = new New.PendingStructuredSuccessor { Target = inner };

        Assert.Equal(Block, New.StructuredSuccessor.Resolve(outer, null));
        Assert.Null(New.StructuredSuccessor.Resolve(new New.PendingStructuredSuccessor(), null));
    }

    [Fact]
    public void ARedispatchWithoutACounterLeavesAndADispatchToNoBlockOrExitLeadsNowhere()
    {
        var frame = new New.StructuredDispatcherFrame([Block],
            ImmutableDictionary<New.StructuredBlockId, New.PendingStructuredSuccessor>.Empty);
        var after = new New.BlockStructuredSuccessor(new(7));

        Assert.Equal(new New.StructuredBlockId(7),
            New.StructuredSuccessor.Resolve(new New.RedispatchStructuredSuccessor(frame, after), null));
        Assert.Equal(Block, New.StructuredSuccessor.Resolve(new New.RedispatchStructuredSuccessor(frame, after), Block));
        Assert.Null(New.StructuredSuccessor.Resolve(new New.DispatchStructuredSuccessor(frame, new(9)), null));
    }
}
