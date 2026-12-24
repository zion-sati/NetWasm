// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IOrdinalLiteralCallFormReader
{
    // What the instruction calls, when it is one of string's ordinal-capable comparisons; otherwise null.
    OrdinalLiteralCallForm? Read(CilInstruction instruction);
}
