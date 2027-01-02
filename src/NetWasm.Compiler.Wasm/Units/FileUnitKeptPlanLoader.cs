// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Desktop: the plans alone of the compile kept beside the units.</summary>
internal sealed class FileUnitKeptPlanLoader(IUnitFilePieceReader pieces) : IUnitKeptPlanLoader
{
    private readonly IUnitFilePieceReader _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));

    public ImmutableArray<ReadOnlyMemory<byte>> Load(string location, Guid compile)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        var plans = _pieces.Read(UnitStoreFiles.PlansPath(location));
        return plans.Compile == compile ? plans.Pieces : [];
    }
}
