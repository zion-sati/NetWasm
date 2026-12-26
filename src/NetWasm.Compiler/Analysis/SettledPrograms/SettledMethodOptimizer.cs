// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.SettledPrograms;

// A settled body is what the compile emits, so it stays as it is.
internal sealed class SettledMethodOptimizer : IManagedMethodOptimizer
{
    public CilMethodBody Optimize(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return method.Body;
    }
}
