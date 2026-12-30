// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;

namespace NetWasm.Compiler.Analysis.StructComparisons;

internal sealed class ComparedFieldMethodReader(IStructComparisonPlanner planner, IStructFieldMethodResolver methods) : IComparedFieldMethodReader
{
    private readonly IStructComparisonPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IStructFieldMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public IEnumerable<MethodInstanceModel> Read(CliTypeIdentity type, StructComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _planner.Plan(type, comparison).Where(static field => field.Answer != FieldAnswer.Value).Select(field => _methods.Resolve(field, comparison));
    }
}
