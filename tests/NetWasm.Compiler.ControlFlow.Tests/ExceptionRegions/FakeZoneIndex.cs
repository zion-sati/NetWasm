// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

// Zones that answer what a test sets them to.
internal sealed class FakeZoneIndex : ExceptionZoneIndex
{
    public Func<int, bool> Any { get; init; } = static _ => false;
    public Func<int, bool> Filter { get; init; } = static _ => false;
    public Func<int, bool> Cleanup { get; init; } = static _ => false;
    public Func<int, bool> Catch { get; init; } = static _ => false;
    public Func<int, bool> Tries { get; init; } = static _ => false;
    public Func<int, int, bool> SameZones { get; init; } = static (_, _) => true;
    public Func<int, int, bool> Leaves { get; init; } = static (_, _) => false;
    public Func<int, int, bool> Entering { get; init; } = static (_, _) => false;

    internal override bool InAny(int offset) => Any(offset);
    internal override bool InFilter(int offset) => Filter(offset);
    internal override bool InFinallyOrFault(int offset) => Cleanup(offset);
    internal override bool InCatch(int offset) => Catch(offset);
    internal override bool OnlyInTries(int offset) => Tries(offset);
    internal override bool Same(int left, int right) => SameZones(left, right);
    internal override bool LeavesFilterFinallyOrFault(int source, int target) => Leaves(source, target);
    internal override bool Enters(int source, int target) => Entering(source, target);
}
