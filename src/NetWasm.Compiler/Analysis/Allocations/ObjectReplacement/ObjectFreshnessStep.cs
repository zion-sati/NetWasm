// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// Whether passing a block changed what a handler may start from, and whether the block loads a stale local.
internal readonly record struct ObjectFreshnessStep(bool Changed, bool LoadsStale);
