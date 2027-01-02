// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal sealed class StateNumberEraser : IStateNumberEraser
{
    public void Erase(StateWalk walk, StateValue value)
    {
        ArgumentNullException.ThrowIfNull(walk);
        // Nothing pushed a number that came in with the point.
        if (value.Pushed is { } position) walk.Kept[position] = null;
    }
}
