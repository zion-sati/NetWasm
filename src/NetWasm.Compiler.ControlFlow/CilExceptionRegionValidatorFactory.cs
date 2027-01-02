// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExceptionRegions;

namespace NetWasm.Compiler.ControlFlow;

// Composes the exception region validator and its steps.
internal static class CilExceptionRegionValidatorFactory
{
    public static ICilExceptionRegionValidator Create() => new CilExceptionRegionValidator(
        new UnprotectedBodyValidator(),
        new ExceptionClauseValidator(),
        new ExceptionZoneIndexer(new ExceptionZoneLister(), new NestedZoneBuilder(), new ZoneSetBuilder()),
        new ExceptionRegionPlacementValidator(),
        new LocalAllocationPlacementValidator(),
        new ExceptionTransferValidator());
}
