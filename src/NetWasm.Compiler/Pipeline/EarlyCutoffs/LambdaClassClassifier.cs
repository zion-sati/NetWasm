// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// `<>c` or `<>c__DisplayClass5_0`.
internal sealed class LambdaClassClassifier : ILambdaClassClassifier
{
    public bool IsLambdaClass(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.AsSpan(name.LastIndexOfAny(['+', '.']) + 1).StartsWith("<>c", StringComparison.Ordinal);
    }
}
