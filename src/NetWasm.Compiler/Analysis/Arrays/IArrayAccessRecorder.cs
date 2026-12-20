// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// What one kind of access proves about the reference it dereferences, a slot or a row, and the index it checks: each
// recorder takes the operations of its kind, which no other recorder takes.
internal interface IArrayAccessRecorder
{
    ImmutableArray<CilOperation> Operations { get; }

    void Record(ArrayAccessSite site, ArrayAccessFacts facts);
}
