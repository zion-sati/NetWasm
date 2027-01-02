// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

/// <summary>
/// The methods whose bodies a compile ran to compute a call of constants (ConstantCallEvaluator). Few calls are of constants
/// without optimizations, only those a field nothing writes leaves, so these are recorded by method rather than as a fact of
/// every body: an edit of one compiles its callers again.
/// </summary>
internal interface IEvaluatedMethodLedger
{
    ImmutableHashSet<EntityKey> Methods { get; }

    void Add(EntityKey method);
}
