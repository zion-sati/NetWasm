// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IPlannedCallWriter
{
    // The body with each planned call on its object a direct call to the method it reaches, a construction's the
    // constructor's after the object's creation.
    DirectCalls Write(CilMethodBody body, ImmutableArray<ObjectCall> calls);
}

// A body whose planned calls are direct, and those calls' offsets in it.
internal sealed record DirectCalls(CilMethodBody Body, ImmutableHashSet<int> Offsets);
