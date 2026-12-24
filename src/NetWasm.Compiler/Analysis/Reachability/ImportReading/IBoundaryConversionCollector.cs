// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface IBoundaryConversionCollector
{
    // The conversion each value needs, by name, each also enqueued.
    ImmutableDictionary<string, MethodInstanceModel> Collect(
        IEnumerable<BoundaryValue> values, ImmutableArray<MethodInstanceModel>.Builder enqueuedMethods);
}
