// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IIdentityOperandReader
{
    // The operand on top of the stack that a binary operation leaves as it was, or null.
    RangeValue? Read(CilOperation operation, ImmutableList<RangeValue>.Builder stack);
}
