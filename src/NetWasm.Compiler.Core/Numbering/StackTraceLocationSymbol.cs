// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Numbering;

/// <summary>The stack-trace symbol of the code from an IL offset of a method to the method's next one.</summary>
public readonly record struct StackTraceLocationSymbol(int Offset, int SymbolId);
