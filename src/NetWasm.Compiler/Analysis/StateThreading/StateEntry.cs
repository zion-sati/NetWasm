// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Where control enters a method from outside its code: the offset, what each state local holds there and the stack, as a
// StatePoint has them.
internal sealed record StateEntry(int Offset, ImmutableArray<int?> Values, ImmutableArray<int?> Stack);
