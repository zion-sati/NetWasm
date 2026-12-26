// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface IComparedValueReader
{
    // Takes a comparison's operands: the one that is not a constant, and what the comparison says of it. Null where neither is one.
    ComparedValue? Read(ValueWalk walk, CilOperation operation);
}
