// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.CheckedSpans;

// The call at Index works out the address of an Element of the span whose first element's address the local Span holds and
// whose length the local Length holds, at a place in it that a check just ahead showed to be below that length.
internal readonly record struct CheckedSpanAccess(int Index, int Span, int Length, CliTypeIdentity Element);
