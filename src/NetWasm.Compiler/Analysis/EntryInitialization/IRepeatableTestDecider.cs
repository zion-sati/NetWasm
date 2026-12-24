// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal interface IRepeatableTestDecider
{
    // Whether a copy of the loop header can run first, before the header itself.
    bool IsRepeatable(IReadOnlyList<CilInstruction> header);
}
