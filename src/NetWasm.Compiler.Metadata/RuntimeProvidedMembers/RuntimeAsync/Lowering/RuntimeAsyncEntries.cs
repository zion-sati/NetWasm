// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// Where the lowered body is entered: at its start; at a label before a protected block it opens with (BodyEntry); at
// each outer point, by its head's offset; at the innermost protected block where blocks share a start, which branches
// back to it go to; and, by region index, where each such block now starts.
internal sealed record RuntimeAsyncEntries(
    CilBodyLabel Start,
    CilBodyLabel? BodyEntry,
    IReadOnlyDictionary<int, RuntimeAsyncPoint> LoopAt,
    IReadOnlyDictionary<CilBodyLabel, (CilBodyLabel Label, int Start, int End)> InnermostStarts,
    IReadOnlyDictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>> NestedRuns,
    IReadOnlyDictionary<int, CilBodyLabel> RunStarts);
