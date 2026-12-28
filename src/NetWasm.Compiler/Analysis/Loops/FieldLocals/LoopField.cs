// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// A field of the struct, or of the object, in the local Variable that a loop reads from a local of its own. Reads and Stores:
// the loop's loads of the field and its stores of a value the local can hold. Reloads: the instructions after which only
// memory has the field's value. WriteBacks: the instructions ahead of which the local's value goes to memory, as it does at
// the loop's end; null when each store writes memory too.
internal sealed record LoopField(
    int Variable, FieldPath Path, CliTypeIdentity Type, ImmutableArray<int> Reads, ImmutableArray<int> Stores, ImmutableArray<int> Reloads,
    ImmutableArray<int>? WriteBacks = null);
