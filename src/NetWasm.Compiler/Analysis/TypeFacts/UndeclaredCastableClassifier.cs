// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// The answer of a program whose System library has no IDynamicInterfaceCastable: no type can implement it.
internal sealed class UndeclaredCastableClassifier : IDynamicCastableClassifier
{
    public bool IsCastable(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return false;
    }
}
