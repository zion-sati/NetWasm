// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal interface IValueTypeEqualityFieldPlanner
{
    ImmutableArray<ValueTypeEqualityField> Plan(CliTypeIdentity type, StructComparison comparison);
}
