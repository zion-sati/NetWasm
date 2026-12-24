// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal interface IYoungStackAger
{
    // What a collection does to the followed stack: every young object may be moved on, and a null stays null.
    void Age(List<YoungValue> stack);
}
