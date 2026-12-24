// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

internal static class TryReentryFixtures
{
    internal static CilInstruction At(int offset, CilOperation operation, int? target = null) =>
        new(offset, offset + 1, operation, target is { } destination ? new CilOperand.BranchTarget(destination) : new CilOperand.None());

    internal static CilExceptionRegion Region(CilExceptionRegionKind kind, int tryOffset, int tryLength, int handlerOffset,
        int handlerLength, int? filter = null) =>
        new(kind, tryOffset, tryLength, handlerOffset, handlerLength, null, filter);

    internal static CilExceptionRegion Catch(int tryOffset, int tryLength, int handlerOffset, int handlerLength) =>
        Region(CilExceptionRegionKind.Catch, tryOffset, tryLength, handlerOffset, handlerLength);

    internal static CilExceptionRegion Finally(int tryOffset, int tryLength, int handlerOffset, int handlerLength) =>
        Region(CilExceptionRegionKind.Finally, tryOffset, tryLength, handlerOffset, handlerLength);

    internal static ExceptionZone Try(int start, int end) => new(start, end, ExceptionZoneKind.Try);

    internal static ExceptionZone Handler(int start, int end) => new(start, end, ExceptionZoneKind.Handler);

    // nop; try { nop; again: nop; leave after } catch { pop; leave again } nop; after: ret
    internal static readonly ImmutableArray<CilInstruction> Reentering =
    [
        At(0, CilOperation.Nop), At(1, CilOperation.Nop), At(2, CilOperation.Nop), At(3, CilOperation.Leave, 7),
        At(4, CilOperation.Pop), At(5, CilOperation.Leave, 2), At(6, CilOperation.Nop), At(7, CilOperation.Return),
    ];

    internal static readonly ImmutableArray<CilExceptionRegion> ReenteringRegions = [Catch(1, 3, 4, 2)];

    internal static readonly ExceptionZone Reentered = Try(1, 4);

    internal static IReadOnlyDictionary<int, TryReentry> Reentries() =>
        new Dictionary<int, TryReentry> { [5] = new(Reentered, 2) };

    // The re-entered try has local 3 and one target.
    internal static TryEntryPlan ReenteringPlan() => new(
        new Dictionary<int, ExceptionZone[]> { [1] = [Reentered] },
        new Dictionary<ExceptionZone, int> { [Reentered] = 3 },
        new Dictionary<ExceptionZone, int[]> { [Reentered] = [2] });

    // Its entry point and dispatch take eight instructions, and its catch's leave three.
    internal static TryEntryPlacement ReenteringPlacement() => new(
        new Dictionary<int, int> { [0] = 0, [1] = 9, [2] = 10, [3] = 11, [4] = 12, [5] = 13, [6] = 16, [7] = 17, [8] = 18 },
        new Dictionary<ExceptionZone, int> { [Reentered] = 1 },
        18);

    internal static readonly ExceptionZone Outer = Try(0, 7);
    internal static readonly ExceptionZone Inner = Try(0, 2);

    // Two tries that start together, both entered by branches: the outer's entry point is first.
    internal static TryEntryPlan NestedPlan() => new(
        new Dictionary<int, ExceptionZone[]> { [0] = [Outer, Inner] },
        new Dictionary<ExceptionZone, int>(),
        new Dictionary<ExceptionZone, int[]>());

    internal static TryEntryPlacement NestedPlacement() => new(
        Enumerable.Range(0, 11).ToDictionary(offset => offset, offset => offset + 2),
        new Dictionary<ExceptionZone, int> { [Outer] = 0, [Inner] = 1 },
        12);
}
