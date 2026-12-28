// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal sealed class EveryLoopFieldSelector : ILoopFieldSelector
{
    public static EveryLoopFieldSelector Instance { get; } = new();

    private EveryLoopFieldSelector()
    {
    }

    public IReadOnlyList<(RoslynLoop Loop, LoopField Field)> Select(CilMethodBody body, IReadOnlyList<(RoslynLoop Loop, LoopField Field)> fields) => fields;
}
