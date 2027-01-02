// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A block's parts, as the walk finds them.
internal sealed class ValueBlockParts
{
    private readonly List<ValuePartFacts> _parts = [new()];

    internal List<ValuePartFacts> Parts => _parts;

    // The part the walk is in; the last, once it left the block.
    internal ValuePartFacts Current => _parts[^1];

    internal int CurrentIndex => _parts.Count - 1;

    // What the conditional branch it ends with tests, and where that takes it.
    internal ComparedValue? Tested { get; set; }
    internal ValueBranch? Branch { get; set; }
    // The stack it leaves; null for a block nothing reaches.
    internal ValueSlot[]? Left { get; set; }

    // The code from here on runs once the instruction can end.
    internal void EndPart(ValueEnding ending)
    {
        Current.Ending = ending;
        _parts.Add(new());
    }

    internal ValueBlock Build() => new([.. _parts.Select(static part => part.Build())], Branch);
}
