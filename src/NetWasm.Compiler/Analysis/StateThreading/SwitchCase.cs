// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.StateThreading;

// A case of a lowered switch (LoweredSwitchChain): the instruction its chain starts at, its number, and how many cases the
// chain has.
internal readonly record struct SwitchCase(int Start, int Index, int Count);
