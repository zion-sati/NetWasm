// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Generations;

/// <summary>
/// No chain, for the method fingerprints of a hot-reload build: it proves no constructor's object young
/// (HotReloadPreparationBuilder), so an edit may put a call before the constructor that a constructor calls.
/// </summary>
internal sealed class NoYoungConstructorChains : IYoungConstructorChainReader
{
    public IEnumerable<(int Index, MethodInstanceModel Target)> Read(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        return [];
    }
}
