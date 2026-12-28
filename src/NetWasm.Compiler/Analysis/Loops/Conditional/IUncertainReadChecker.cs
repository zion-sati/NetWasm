// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.SpanLengths;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IUncertainReadChecker
{
    // The body with an index check for each of its uncertain reads; null when nothing gives the length for one.
    GuardedBody? Check(GuardedBody body, ISpanLengths lengths);
}
