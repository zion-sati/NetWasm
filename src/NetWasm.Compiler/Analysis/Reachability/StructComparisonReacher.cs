// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;

namespace NetWasm.Compiler.Analysis.Reachability;

// The compiler writes both methods for each struct, so no body names what they call. Only the structs they are reached for
// are planned, and what they call is taken as called with any arguments.
internal sealed class StructComparisonReacher(IStructComparisonResolver comparisons, IComparedFieldMethodReader fields) : IStructComparisonReacher
{
    private readonly IStructComparisonResolver _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IComparedFieldMethodReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public void Reach(ReachabilitySession session, MethodInstanceModel method, CliTypeIdentity receiver)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(receiver);
        if (_comparisons.Resolve(method) is not { } comparison || !session.StructComparisons.Add((receiver, comparison))) return;
        foreach (var asked in _fields.Read(receiver, comparison)) session.EnqueueGenerated(asked);
    }
}
