// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class UntrackedSlotFinderTests
{
    [Fact]
    public void FindsAddressedSlotsAndThoseAHandlerOrFilterStores()
    {
        CilExceptionRegion[] regions =
        [
            new(CilExceptionRegionKind.Catch, 0, 1, 6, 2, null, null),
            new(CilExceptionRegionKind.Filter, 0, 1, 10, 1, null, 8),
        ];
        var body = Body([IntType, IntType, IntType, IntType], [IntType, IntType, IntType, IntType], false, regions,
            Code(CilOperation.LoadArgumentAddress, 0),
            Code(CilOperation.LoadLocalAddress, 0),
            Code(CilOperation.StoreArgument, 1),
            Code(CilOperation.StoreLocal, 1),
            Code(CilOperation.Nop),
            Code(CilOperation.Nop),
            Code(CilOperation.StoreArgument, 2),
            Code(CilOperation.StoreLocal, 2),
            Code(CilOperation.StoreArgument, 3),
            Code(CilOperation.StoreLocal, 3),
            Code(CilOperation.Nop));

        // Arguments 0 (addressed), 2 (in the handler), 3 (in the filter); locals 0, 2 and 3 after the four arguments.
        Assert.Equal([0, 2, 3, 4, 6, 7], new UntrackedSlotFinder().Find(body, 4).Order());
    }
}
