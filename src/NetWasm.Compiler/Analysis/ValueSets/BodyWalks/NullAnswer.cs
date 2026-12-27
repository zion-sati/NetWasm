// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// What a method returns whenever one of its arguments is null, or zero.
internal readonly record struct NullAnswer(int Argument, int Value);
