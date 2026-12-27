// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal sealed class IterationValuesFactory(ICilSlotLivenessAnalyzer liveness) : IIterationValuesFactory
{
    private readonly ICilSlotLivenessAnalyzer _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));

    public IIterationValues Create(CilMethodBody method, IReadOnlyDictionary<int, int> indices) =>
        new IterationValues(_liveness, method, indices);
}
