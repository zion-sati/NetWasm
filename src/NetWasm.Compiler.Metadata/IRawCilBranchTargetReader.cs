// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Reflection.Emit;

namespace NetWasm.Compiler.Metadata;

internal interface IRawCilBranchTargetReader
{
    // The offsets a branch or switch operand names, from the displacement at the operand's position.
    ImmutableArray<int> Read(OpCode code, ReadOnlySpan<byte> bytes, int position, int size);
}
