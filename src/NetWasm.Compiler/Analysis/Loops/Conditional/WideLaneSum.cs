// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A sum of 32-bit lanes in two 64-bit ones: Begin makes it 0, Add adds the lanes and Push pushes the sum of both.
internal sealed record WideLaneSum(ImmutableArray<CilInstruction> Begin, ImmutableArray<CilInstruction> Add, ImmutableArray<CilInstruction> Push);
