// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The last compile, its facts and its plans, read for a compile with the same options.</summary>
internal sealed record KeptCompilation(UnitKeptCompile Compile, KeptCompilationFacts Facts, UnitPlans Plans);
