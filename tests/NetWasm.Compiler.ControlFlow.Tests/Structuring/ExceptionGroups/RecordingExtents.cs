// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// Ends code a hundred past its first target, and records what was asked.
internal sealed class RecordingExtents : IContinuationExtentFinder
{
    public List<(string Targets, int Start, int Boundary, int MethodEnd)> Asked { get; } = [];

    public int End(ControlFlowGraph graph, IReadOnlyCollection<int> targets, int start, int boundary, int methodEnd)
    {
        Asked.Add((string.Join(",", targets), start, boundary, methodEnd));
        return 100 + targets.First();
    }
}
