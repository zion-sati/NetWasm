// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// A method that calls connect to: one for each name, however many instances the program has of it.
internal sealed class FlowTarget(FlowEndNodes nodes)
{
    public FlowEndNodes Nodes { get; } = nodes;

    // Whether a call that connected to it has reached it.
    public bool Reached { get; set; }
}
