// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

internal interface IHeldValueTypeReader
{
    // The type of each value on the stack before the instruction at the index, bottom first, null for one not known;
    // null where the body's stack cannot be followed.
    ImmutableArray<CliTypeIdentity?>? Read(InliningCaller caller, int index);
}
