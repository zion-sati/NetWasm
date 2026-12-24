// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncHandlerSkipFinderTests
{
    // A filter does not match at its endfilter, which ends where its handler starts.
    [Fact]
    public void SkipsTheHandlersAndFiltersOfProtectedBlocksThatHoldAnAwait()
    {
        var labels = Enumerable.Range(0, 12).ToDictionary(offset => offset, _ => new CilBodyLabel());
        var body = Body([.. Enumerable.Range(0, 12)
                .Select(offset => new CilInstruction(offset, offset + 1, CilOperation.Nop, new CilOperand.None()))],
            Region(CilExceptionRegionKind.Catch, 0, 2, 4, 1),
            Region(CilExceptionRegionKind.Filter, 0, 3, 7, 1, filter: 5),
            Region(CilExceptionRegionKind.Finally, 8, 2, 10, 1));

        var skips = new RuntimeAsyncHandlerSkipFinder().Find(body, [Site(1, 1)], labels);

        Assert.Equal([4, 5], skips.Keys.Order());
        Assert.Equal(new(CilExceptionRegionKind.Catch, null), skips[4]);
        Assert.Equal(new(CilExceptionRegionKind.Filter, labels[6]), skips[5]);
    }
}
