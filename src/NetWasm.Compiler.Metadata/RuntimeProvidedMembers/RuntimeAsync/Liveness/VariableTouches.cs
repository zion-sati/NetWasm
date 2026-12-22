// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// What each instruction does to the variables it touches, in order; null where it touches none. A variable is a local
// by its index, or an argument after the locals.
internal sealed record VariableTouches(IReadOnlyList<IReadOnlyList<VariableTouch>?> ByPosition)
{
    // Whether the variable is live before the instruction given whether it is live after: its touches applied in
    // order, the last that touches the variable deciding. The node after the last instruction touches nothing.
    public bool LiveBefore(int position, int variable, bool liveAfter)
    {
        var live = liveAfter;
        if (position == ByPosition.Count || ByPosition[position] is not { } touches) return live;
        foreach (var touch in touches)
        {
            if (touch.Variable == variable) live = touch.Reads;
        }
        return live;
    }
}
