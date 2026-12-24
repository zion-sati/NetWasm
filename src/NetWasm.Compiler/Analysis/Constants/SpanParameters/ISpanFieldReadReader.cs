// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

internal interface ISpanFieldReadReader
{
    // The character span field loads that follow the ldarga at position: one directly after it, or the ones scalar
    // replacement writes for an inlined callee's copy (ldarga; dup; ldfld; stloc; ldfld).
    SpanFieldReads Read(ImmutableArray<CilInstruction> instructions, int position);
}
