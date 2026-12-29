// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal interface IUndisposedObjectFinder
{
    // The objects that a local holds among others, and that no handler does anything for.
    ImmutableArray<UndisposedObject> Find(CilMethodBody body);
}
