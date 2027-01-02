// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

internal interface ITypeObjectRunFinder
{
    // The runs of objects that lie size bytes apart, in address order.
    ImmutableArray<TypeObjectRun> Find(IEnumerable<int> addresses, int size);
}
