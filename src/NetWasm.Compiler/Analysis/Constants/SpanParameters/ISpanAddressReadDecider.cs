// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

internal interface ISpanAddressReadDecider
{
    // Whether the ldarga at position is followed only by reads of the character span it addresses, which leave the
    // parameter as its caller passed it.
    bool ReadsOnly(ImmutableArray<CilInstruction> instructions, int position);
}
