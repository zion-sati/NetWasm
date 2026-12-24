// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal interface IYoungStackResetter
{
    // Starts the followed stack again at the depth, knowing nothing of its values.
    void Reset(List<YoungValue> stack, int depth);
}
