// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal interface IFollowedConstructorReader
{
    // The fields the constructor sets, in order, when the object it makes can be followed; null when it cannot.
    ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor);
}
