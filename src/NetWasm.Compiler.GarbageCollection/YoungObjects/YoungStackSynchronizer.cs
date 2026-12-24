// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal sealed class YoungStackSynchronizer(IYoungStackResetter resetter) : IYoungStackSynchronizer
{
    private readonly IYoungStackResetter _resetter = resetter ?? throw new ArgumentNullException(nameof(resetter));

    public bool Synchronize(List<YoungValue> stack, ImmutableArray<CliValueKind> next)
    {
        ArgumentNullException.ThrowIfNull(stack);
        if (next.IsDefault) return false;
        _resetter.Reset(stack, next.Length);
        return true;
    }
}
