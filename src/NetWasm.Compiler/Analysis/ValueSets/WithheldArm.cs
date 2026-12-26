// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets;

// A side of a running block's branch that no arriving value takes, whose block nothing else runs: the branch's offset, that
// block's, the values that arrive and those that would take it.
internal sealed record WithheldArm(int Branch, int Target, ValueSet Arriving, ValueSet Accepted);
