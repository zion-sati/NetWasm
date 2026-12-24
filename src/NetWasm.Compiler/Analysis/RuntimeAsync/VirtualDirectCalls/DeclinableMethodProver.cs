// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;

internal sealed class DeclinableMethodProver(IRuntimeIntrinsicRegistry intrinsics) : IDeclinableMethodProver
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool Prove(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return !_intrinsics.TryGetIntrinsic(method.Definition.Key, out _) && method.Definition.NativeImport is null &&
            method.Definition.JSImport is null && method.Definition.WitImport is null;
    }
}
