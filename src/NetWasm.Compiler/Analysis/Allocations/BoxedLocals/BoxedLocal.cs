// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// A local that holds boxes of one struct type, by where they are made, null, by where it is loaded, or what the other stores
// store, with the calls on it and the tests of it for null, by their loads.
internal sealed record BoxedLocal(
    int Local,
    CliTypeIdentity Type,
    ImmutableArray<int> Boxes,
    ImmutableArray<int> Nulls,
    ImmutableArray<int> Others,
    ImmutableArray<(int Load, MethodInstanceModel Method)> Calls,
    ImmutableArray<int> Tests);
