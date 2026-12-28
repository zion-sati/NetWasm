// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

internal sealed class CilExceptionRegionValidator(
    IUnprotectedBodyValidator unprotected,
    IExceptionClauseValidator clauses,
    IExceptionZoneIndexer indexer,
    IExceptionRegionPlacementValidator placement,
    ILocalAllocationPlacementValidator allocations,
    IExceptionTransferValidator transfers) : ICilExceptionRegionValidator
{
    private readonly IUnprotectedBodyValidator _unprotected = unprotected ?? throw new ArgumentNullException(nameof(unprotected));
    private readonly IExceptionClauseValidator _clauses = clauses ?? throw new ArgumentNullException(nameof(clauses));
    private readonly IExceptionZoneIndexer _indexer = indexer ?? throw new ArgumentNullException(nameof(indexer));
    private readonly IExceptionRegionPlacementValidator _placement = placement ?? throw new ArgumentNullException(nameof(placement));
    private readonly ILocalAllocationPlacementValidator _allocations = allocations ?? throw new ArgumentNullException(nameof(allocations));
    private readonly IExceptionTransferValidator _transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));

    public void Validate(CilMethodBody body, int methodEnd)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.ExceptionRegions.IsEmpty)
        {
            _unprotected.Validate(body);
            return;
        }
        _clauses.Validate(body, methodEnd);
        var zones = _indexer.Index(body);
        _placement.Validate(body, zones);
        _allocations.Validate(body, zones);
        _transfers.Validate(body, zones);
    }
}
