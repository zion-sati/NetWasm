// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The original loop runs beside its copy (LoopVersionPlacementPolicy.InFunction).
internal sealed class InFunctionLoopVersionFallback : ILoopVersionFallback
{
    public static readonly InFunctionLoopVersionFallback Instance = new();

    private InFunctionLoopVersionFallback()
    {
    }

    public ImmutableArray<CilInstruction> Fallback(CilMethodBody body, int jump, IReadOnlyList<int> entries) => [];
}
