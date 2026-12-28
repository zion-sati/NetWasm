// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// A local that holds null or a box of the struct type nobody else has. By index in the body: the boxes made for it, each
// right before its store, the nulls stored to it, and its loads: those a call takes as its receiver, with the struct's own
// method it reaches, and those a branch tests.
internal sealed record BoxedLocal(
    int Local,
    CliTypeIdentity Type,
    ImmutableArray<int> Boxes,
    ImmutableArray<int> Nulls,
    ImmutableArray<(int Load, MethodInstanceModel Method)> Calls,
    ImmutableArray<int> Tests);
