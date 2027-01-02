// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// A protected part is entered from its landing alone, and at its entry.
internal sealed class SplitTargetReader : ISplitTargetReader
{
    public CodeLabel Read(RegionSplit split, int block)
    {
        ArgumentNullException.ThrowIfNull(split);
        return split.PartOf.TryGetValue(block, out var part) && split.Parts[part].IsProtected ? new CodeLabel.Landing(part) : new CodeLabel.Block(block);
    }
}
