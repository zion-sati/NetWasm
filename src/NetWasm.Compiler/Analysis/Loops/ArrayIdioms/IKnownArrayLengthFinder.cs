// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal interface IKnownArrayLengthFinder
{
    // Locals that hold an array of a known length wherever they are read: stored once, from a newarr of a constant length,
    // ahead of the method's first control transfer and protected region, and never addressed, so every path stores the
    // local before it reads it.
    IReadOnlyDictionary<int, int> Find(CilMethodBody body);
}
