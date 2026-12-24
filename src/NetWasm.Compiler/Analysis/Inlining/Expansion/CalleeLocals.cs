// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// The caller's locals that hold the callee's arguments and locals: the first of each.
internal readonly record struct CalleeLocals(int ArgumentStart, int LocalStart);
