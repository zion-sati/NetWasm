// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.StateThreading.Counters;

// A number in the code that a local is set to, compared with or moved by, by its index in the body, and the one to have there
// once the local counts from another start.
internal readonly record struct CounterNumber(int Index, int Value);
