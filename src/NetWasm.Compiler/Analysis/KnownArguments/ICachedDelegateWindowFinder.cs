// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface ICachedDelegateWindowFinder
{
    // The code from `start` that takes the delegate a static field caches, or makes it and caches it when the field is null.
    // `entered` holds the offsets reached other than from the instruction before. Null when other code starts there.
    CachedDelegateWindow? Find(CilMethodBody body, int start, IReadOnlySet<int> entered);
}
