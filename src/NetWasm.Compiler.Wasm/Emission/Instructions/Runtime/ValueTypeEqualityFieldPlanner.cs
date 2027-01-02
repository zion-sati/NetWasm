// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal sealed class ValueTypeEqualityFieldPlanner(
    IStructComparisonPlanner comparisons,
    IStructFieldMethodResolver methods,
    IInstanceFieldLayoutProvider layouts,
    IValueLayoutProvider values) : IValueTypeEqualityFieldPlanner
{
    private readonly IStructComparisonPlanner _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IStructFieldMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IInstanceFieldLayoutProvider _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<ValueTypeEqualityField> Plan(CliTypeIdentity type, StructComparison comparison) =>
    [
        .. _comparisons.Plan(type, comparison).Select(field => new ValueTypeEqualityField(field.Path.Sum(Offset), field.Type)
        {
            Method = field.Answer == FieldAnswer.Value ? null : _methods.Resolve(field, comparison),
        }),
    ];

    private int Offset(StructFieldStep step) =>
        checked(_layouts.GetFieldLayout(step.Field).Offset + step.Element * _values.GetValueLayout(step.Field.FieldType).Size);
}
