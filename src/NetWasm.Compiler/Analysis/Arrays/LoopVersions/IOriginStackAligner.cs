// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal interface IOriginStackAligner
{
    // Keeps the origins in step with the stack: where their counts differ, the stack's origins and the copies made in
    // the block are lost, not the seed.
    void Align(
        List<ValueOrigin> origins,
        Dictionary<int, ValueOrigin> copies,
        IReadOnlyDictionary<int, ValueOrigin> seed,
        ImmutableArray<CliValueKind> stack);
}
