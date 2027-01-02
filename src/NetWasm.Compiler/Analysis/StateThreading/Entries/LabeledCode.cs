// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// Code being written, whose branches name the labels they go to. A label's code runs from where it starts to where it ends.
internal sealed record LabeledCode
{
    public List<LabeledInstruction> Instructions { get; } = [];

    public Dictionary<CodeLabel, int> Starts { get; } = [];

    public Dictionary<CodeLabel, int> Ends { get; } = [];
}
