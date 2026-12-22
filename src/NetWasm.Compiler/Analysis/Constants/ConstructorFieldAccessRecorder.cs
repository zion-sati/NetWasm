// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class ConstructorFieldAccessRecorder : IConstructorFieldAccessRecorder
{
    public void Record(EntityKey field, bool isStore, ConstructorBlockState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.Fields.TryGetValue(field, out var index)) return;
        if (isStore) state.Stored[index] = true;
        else if (state.Failures is { } failures && !state.Stored[index]) failures[index] = true;
    }
}
