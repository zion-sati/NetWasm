// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

using static ZoneBodies;

public sealed class ExceptionRegionPlacementValidatorTests
{
    private static readonly CilMethodBody Method = Nops(8, Region(CilExceptionRegionKind.Catch, 1, 2, 3, 2));

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void RejectsARegionThatStartsInsideAFilter(int inFilter) => AssertDiagnostic(
        () => new ExceptionRegionPlacementValidator().Validate(Method, new FakeZoneIndex { Filter = offset => offset == inFilter }),
        "exception region appears within an exception filter");

    [Fact]
    public void AcceptsRegionsOutsideFilters() =>
        new ExceptionRegionPlacementValidator().Validate(Method, new FakeZoneIndex());
}
