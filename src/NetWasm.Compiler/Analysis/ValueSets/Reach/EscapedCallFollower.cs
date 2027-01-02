// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// The address of the callee was taken: anything can call it.
internal sealed class EscapedCallFollower(IBoundaryOpener boundaries) : ICallFollower
{
    private readonly IBoundaryOpener _boundaries = boundaries ?? throw new ArgumentNullException(nameof(boundaries));

    public void Follow(ValueCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        _boundaries.Open(call.Callee);
    }
}
