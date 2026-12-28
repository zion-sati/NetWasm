// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IHeldDelegateTargetFinder
{
    // The reads of a delegate's target that find what a local or an argument holds: by the index of the read, that of the load
    // the delegate was made over.
    IReadOnlyDictionary<int, int> Find(CilMethodBody body);
}
