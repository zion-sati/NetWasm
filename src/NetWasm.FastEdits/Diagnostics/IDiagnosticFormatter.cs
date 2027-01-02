// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.CodeAnalysis;

namespace NetWasm.FastEdits.Diagnostics;

internal interface IDiagnosticFormatter
{
    // One line for the terminal.
    string Format(Diagnostic diagnostic);
}
