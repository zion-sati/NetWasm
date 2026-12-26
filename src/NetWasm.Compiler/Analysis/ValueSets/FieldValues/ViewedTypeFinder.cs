// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// The receiver flow finds them for reference fields; it follows the same addresses for every field.
internal sealed class ViewedTypeFinder(ReceiverFlowServices services) : IViewedTypeFinder
{
    private readonly ReceiverFlowServices _services = services ?? throw new ArgumentNullException(nameof(services));

    public IReadOnlySet<(CliTypeIdentity Type, bool Statics)> Find(IReceiverFlowProgramView view)
    {
        var engine = new ReceiverFlowEngine(_services, view, IgnoredReceiverFlowSummaries.Instance, NoReceiverFlowSummaryMemo.Instance);
        engine.ReachRoots();
        engine.Settle();
        engine.ReachEverything();
        engine.Settle();
        return engine.ViewedTypes;
    }
}
