// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IAdditionMarker
{
    // The statements as a parser of plain additions reads them.
    MarkedStatements Mark(ReadOnlySpan<CilInstruction> statements);
}
