// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

// What a method's instructions say before any block is planned.
internal sealed record ByRefMethodFacts(
    // The locals and arguments whose address the method takes.
    IReadOnlySet<Slot> Exposed,
    // How many instructions store each slot.
    IReadOnlyDictionary<Slot, int> Stores,
    // The furthest each Unsafe offsetting a range bounds goes, in bytes, by the call's offset.
    IReadOnlyDictionary<int, Int128> Offsets,
    // The array index bounds where each Unsafe.Add starts, by the call's offset.
    IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Bounds,
    // The arguments no caller passes null.
    ImmutableHashSet<int> NonNullArguments);
