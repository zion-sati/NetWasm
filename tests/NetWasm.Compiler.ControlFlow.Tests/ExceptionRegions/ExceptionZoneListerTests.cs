// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

using static ZoneBodies;

public sealed class ExceptionZoneListerTests
{
    [Fact]
    public void ListsEachTryOnceAndEveryFilterAndHandler()
    {
        var body = Nops(20,
            Region(CilExceptionRegionKind.Catch, 0, 2, 2, 2),
            Region(CilExceptionRegionKind.Filter, 0, 2, 6, 2, 4),
            Region(CilExceptionRegionKind.Finally, 8, 2, 10, 2),
            Region(CilExceptionRegionKind.Fault, 12, 2, 14, 2));

        var zones = new ExceptionZoneLister().List(body);

        Assert.Equal(
        [
            new(ExceptionZoneKind.Try, 0, 2, 0, 2),
            new(ExceptionZoneKind.Try, 8, 10, 8, 2),
            new(ExceptionZoneKind.Try, 12, 14, 12, 2),
            new(ExceptionZoneKind.Catch, 2, 4, 0, 1),
            new(ExceptionZoneKind.Filter, 4, 6, 1, 0),
            new(ExceptionZoneKind.Catch, 6, 8, 1, 1),
            new(ExceptionZoneKind.Finally, 10, 12, 2, 1),
            new(ExceptionZoneKind.Fault, 14, 16, 3, 1),
        ], zones);
    }
}
