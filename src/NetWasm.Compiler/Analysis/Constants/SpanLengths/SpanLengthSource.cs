// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Constants.SpanLengths;

// A span whose length is known where an instruction pushes it: how many stack entries the instruction pops, and the length.
internal readonly record struct SpanLengthSource(int Pops, int Length);
