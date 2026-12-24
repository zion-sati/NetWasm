// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IOrdinalLiteralSiteFinder
{
    // The literal the call at the index compares, where it takes one: right before the call, or before the comparison
    // constant, or, on the left, right before a load of an argument or a local; otherwise null.
    OrdinalLiteralSite? Find(ImmutableArray<CilInstruction> instructions, int call, OrdinalLiteralCallForm form);
}
