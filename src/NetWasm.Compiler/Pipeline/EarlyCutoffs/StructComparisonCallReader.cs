// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// As a full compile finds them (Analysis.Reachability.StructComparisonReacher), with the method of the core library that compares or
// hashes a field of a reference type (IntrinsicRequirementReader).
internal sealed class StructComparisonCallReader(IStructComparisonResolver comparisons, IComparedFieldMethodReader fields, IIntrinsicHelperResolver helpers) :
    IStructComparisonCallReader
{
    private readonly IStructComparisonResolver _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IComparedFieldMethodReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IIntrinsicHelperResolver _helpers = helpers ?? throw new ArgumentNullException(nameof(helpers));

    public IReadOnlyList<MethodInstanceModel>? Read(DispatchTargetModel answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (_comparisons.Resolve(answer.Method) is not { } comparison) return null;
        var intrinsic = comparison == StructComparison.Equality ? RuntimeIntrinsic.ValueTypeEquals : RuntimeIntrinsic.ValueTypeGetHashCode;
        return [.. _fields.Read(answer.ReceiverType, comparison), _helpers.Resolve(intrinsic)!];
    }
}
