// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// Records what a specialization relied on, keeping for each parameter only the values every specialization of the
// method saw: each starts from the body the one before left.
internal sealed class ConstantRelianceRecorder : IConstantRelianceRecorder
{
    public void Record(Dictionary<string, HashSet<ScalarConstant>?[]> relied, string method, HashSet<ScalarConstant>?[] values)
    {
        if (relied.TryGetValue(method, out var earlier))
        {
            for (var index = 0; index < values.Length && index < earlier.Length; index++)
            {
                if (earlier[index] is not { } seen) continue;
                if (values[index] is { } kept)
                {
                    values[index] = [.. kept.Where(value => seen.Any(earliest => ArgumentFacts.Covers(earliest, value))),
                        .. seen.Where(value => kept.Any(latest => ArgumentFacts.Covers(latest, value)))];
                }
                else values[index] = [.. seen];
            }
        }
        relied[method] = values;
    }
}
