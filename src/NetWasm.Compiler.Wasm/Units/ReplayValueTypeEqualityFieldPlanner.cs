// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A struct's compared fields as the last compile's units recorded them.</summary>
internal sealed class ReplayValueTypeEqualityFieldPlanner(UnitAnswers answers) : IValueTypeEqualityFieldPlanner
{
    private readonly UnitAnswers _answers = answers ?? throw new ArgumentNullException(nameof(answers));

    public ImmutableArray<ValueTypeEqualityField> Plan(CliTypeIdentity type, StructComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _answers.Get<ImmutableArray<ValueTypeEqualityField>>(
            comparison == StructComparison.Equality ? UnitQueryKind.StructEquality : UnitQueryKind.StructHashCode,
            type.CanonicalName);
    }
}
