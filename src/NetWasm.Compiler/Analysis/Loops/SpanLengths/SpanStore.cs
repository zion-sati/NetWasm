// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.SpanLengths;

// Two stores, of a span's reference and of its length to the local Length, that nothing which reads both comes between: the span's element type, null when it is
// empty or a copy; for a copy, the locals it copies; and the instructions that push and store the two.
internal sealed record SpanStore(int Length, CliTypeIdentity? Type, (int Reference, int Length)? Copied, IReadOnlyList<CilInstruction> Code)
{
    // An array's length throws where there is no array, and a list's size where its array is shorter, between the two stores.
    public bool MayThrow { get; init; }
}
