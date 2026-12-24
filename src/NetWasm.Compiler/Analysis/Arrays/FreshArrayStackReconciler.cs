// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class FreshArrayStackReconciler : IFreshArrayStackReconciler
{
    public void Reconcile(List<FreshArrayFact> slots, int depth, bool afterUnknownEffect)
    {
        // An instruction whose effect is not known here pushes at most one value.
        if (afterUnknownEffect)
        {
            if (depth == 0)
            {
                slots.Clear();
            }
            else
            {
                slots.RemoveRange(depth - 1, slots.Count - (depth - 1));
                slots.Add(FreshArrayFact.Unknown);
            }
        }

        if (slots.Count != depth)
        {
            slots.Clear();
            slots.AddRange(Enumerable.Repeat(FreshArrayFact.Unknown, depth));
        }
    }
}
