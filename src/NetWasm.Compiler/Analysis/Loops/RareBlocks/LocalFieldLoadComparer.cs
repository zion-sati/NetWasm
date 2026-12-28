// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// Loads of one field of one variable into one local, wherever they are. Loads of the same length have the same operations.
internal sealed class LocalFieldLoadComparer : IEqualityComparer<LocalFieldLoad>
{
    public bool Equals(LocalFieldLoad? x, LocalFieldLoad? y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        return x.Code.Select(static instruction => instruction.Operand).SequenceEqual(y.Code.Select(static instruction => instruction.Operand));
    }

    public int GetHashCode(LocalFieldLoad obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        return HashCode.Combine(obj.Variable, obj.Local, obj.Code.Length);
    }
}
