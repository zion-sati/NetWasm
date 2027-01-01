// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ArrayStores;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;

internal sealed class ArrayStoreRunPlanner(ITypeLayoutProvider typeLayouts, ITypeTestRunPlanner runs) : IArrayStoreRunPlanner
{
    private readonly ITypeLayoutProvider _typeLayouts = typeLayouts ?? throw new ArgumentNullException(nameof(typeLayouts));
    private readonly ITypeTestRunPlanner _runs = runs ?? throw new ArgumentNullException(nameof(runs));

    public ImmutableArray<ArrayStoreRuns> Plan(ImmutableArray<ArrayStoreTest> tests) =>
        [.. tests.Select(test => new ArrayStoreRuns(
            _typeLayouts.GetObjectLayout(test.ElementType).TypeId, _runs.Plan(test.ElementType, test.StoredTypes).Matching))];
}
