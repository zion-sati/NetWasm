// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// What a run of the flow follows.
internal sealed record ValueFlowScope(string Follows, bool References, bool OnlyFeasibleArms)
{
    // Every branch goes both ways.
    public static ValueFlowScope Nothing { get; } = new("nothing", References: false, OnlyFeasibleArms: false);

    public static ValueFlowScope EnumsAndBooleans { get; } = new("enum and bool values", References: false, OnlyFeasibleArms: true);

    public static ValueFlowScope EnumsBooleansAndNull { get; } =
        new("enum and bool values, and null", References: true, OnlyFeasibleArms: true);
}
