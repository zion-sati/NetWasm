// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal interface IExposedLocalFinder
{
    // The locals whose address the body takes, which can change without a store instruction.
    IReadOnlySet<int> Find(CilMethodBody body);
}
