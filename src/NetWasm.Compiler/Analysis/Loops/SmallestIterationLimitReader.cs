// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Loops;

internal sealed class SmallestIterationLimitReader(IReadOnlyList<IIterationLimitReader> limits) : IIterationLimitReader
{
    private readonly IReadOnlyList<IIterationLimitReader> _limits = limits ?? throw new ArgumentNullException(nameof(limits));

    public long? Read(int jump, int test) => _limits.Min(limit => limit.Read(jump, test));
}
