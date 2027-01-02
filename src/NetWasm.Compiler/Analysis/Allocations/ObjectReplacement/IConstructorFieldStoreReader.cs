// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IConstructorFieldStoreReader
{
    // The fields a constructor sets, in order, when that is all it does; null when it does anything else.
    ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor);
}
