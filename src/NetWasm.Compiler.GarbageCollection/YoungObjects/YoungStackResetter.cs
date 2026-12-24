// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal sealed class YoungStackResetter : IYoungStackResetter
{
    public void Reset(List<YoungValue> stack, int depth)
    {
        ArgumentNullException.ThrowIfNull(stack);
        stack.Clear();
        for (var slot = 0; slot < depth; slot++) stack.Add(YoungValue.Other);
    }
}
