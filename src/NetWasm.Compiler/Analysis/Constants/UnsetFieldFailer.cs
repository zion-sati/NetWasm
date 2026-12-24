// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class UnsetFieldFailer : IUnsetFieldFailer
{
    public void Fail(ConstructorBlockState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Failures is not { } failures) return;
        for (var field = 0; field < state.Stored.Length; field++) failures[field] |= !state.Stored[field];
    }
}
