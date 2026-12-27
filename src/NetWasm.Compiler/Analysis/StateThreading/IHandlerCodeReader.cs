// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IHandlerCodeReader
{
    // For each of the offsets, which ascend, whether its code is in a handler or a filter.
    ImmutableArray<bool> Read(CilMethodBody body, IEnumerable<int> offsets);
}
