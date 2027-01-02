// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// A struct's compared fields as the last compile's units recorded them. One that no unit asked about, as a struct that an edit adds,
/// is planned from the layouts the last compile answers with.
/// </summary>
internal sealed class ReplayValueTypeEqualityFieldPlanner(UnitAnswers answers, IValueTypeEqualityFieldPlanner unasked) : IValueTypeEqualityFieldPlanner
{
    private readonly UnitAnswers _answers = answers ?? throw new ArgumentNullException(nameof(answers));
    private readonly IValueTypeEqualityFieldPlanner _unasked = unasked ?? throw new ArgumentNullException(nameof(unasked));

    public ImmutableArray<ValueTypeEqualityField> Plan(CliTypeIdentity type, StructComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(type);
        var asked = comparison == StructComparison.Equality ? UnitQueryKind.StructEquality : UnitQueryKind.StructHashCode;
        return _answers.Holds(asked, type.CanonicalName)
            ? _answers.Get<ImmutableArray<ValueTypeEqualityField>>(asked, type.CanonicalName)
            : _unasked.Plan(type, comparison);
    }
}
