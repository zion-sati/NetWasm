// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal sealed class YoungStackAger : IYoungStackAger
{
    public void Age(List<YoungValue> stack)
    {
        ArgumentNullException.ThrowIfNull(stack);
        for (var slot = 0; slot < stack.Count; slot++)
        {
            if (stack[slot] == YoungValue.Young) stack[slot] = YoungValue.Other;
        }
    }
}
