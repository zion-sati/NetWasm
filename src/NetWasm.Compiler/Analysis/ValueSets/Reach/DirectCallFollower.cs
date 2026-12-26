// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// It runs its callee, whose parameters the block's edges feed.
internal sealed class DirectCallFollower(RunningCode code) : ICallFollower
{
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));

    public void Follow(ValueCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        _code.Reach(call.Callee);
    }
}
