// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

internal static class LeaveChainFixtures
{
    internal static CilInstruction At(int offset, CilOperation operation, int? target = null) =>
        new(offset, offset + 1, operation, target is { } destination ? new CilOperand.BranchTarget(destination) : new CilOperand.None());

    internal static CilExceptionRegion Catch(int tryOffset, int tryLength, int handlerOffset, int handlerLength) =>
        new(CilExceptionRegionKind.Catch, tryOffset, tryLength, handlerOffset, handlerLength, null, null);

    internal static CilExceptionRegion Finally(int tryOffset, int tryLength, int handlerOffset, int handlerLength) =>
        new(CilExceptionRegionKind.Finally, tryOffset, tryLength, handlerOffset, handlerLength, null, null);

    internal static int Target(CilInstruction instruction) =>
        Assert.IsType<CilOperand.BranchTarget>(instruction.Operand).Offset;

    // try { try { nop; leave after } catch { pop; leave after } } finally { endfinally } after: ret
    internal static readonly ImmutableArray<CilInstruction> Nested =
    [
        At(0, CilOperation.Nop),
        At(1, CilOperation.Leave, 5),
        At(2, CilOperation.Pop),
        At(3, CilOperation.Leave, 5),
        At(4, CilOperation.EndFinally),
        At(5, CilOperation.Return),
    ];

    internal static readonly ImmutableArray<CilExceptionRegion> NestedRegions = [Catch(0, 2, 2, 2), Finally(0, 4, 4, 1)];

    // The nested body's scopes, outer first: the outer try, the inner try, the inner handler, the outer handler.
    internal static readonly ExceptionScopes NestedScopes = new(
        [new(0, 4), new(0, 2), new(2, 4), new(4, 5)],
        [-1, 0, 0, -1],
        [0, 1, 1, 0]);

    internal static readonly int[] NestedInnermost = [1, 1, 2, 2, 3, -1];

    // Both inner leaves exit their block and the outer try, towards the end.
    internal static IReadOnlyDictionary<int, LeaveExit> NestedExits() => new Dictionary<int, LeaveExit>
    {
        [1] = new([1, 0], 5),
        [3] = new([2, 0], 5),
    };

    // The outer try is passed on the way to the end only.
    internal static ScopePassage NestedPassage() => new(new Dictionary<int, int> { [0] = 5 });

    // Both inner leaves go first to one added leave at the end of the outer try, from the first leave.
    internal static ChainHops NestedHops() => new(
        [new ChainStep(0, 5)],
        new Dictionary<ChainStep, int> { [new ChainStep(0, 5)] = 1 },
        new Dictionary<int, ChainStep> { [1] = new ChainStep(0, 5), [3] = new ChainStep(0, 5) });

    internal static ChainPlan NestedPlan() => new(NestedScopes, NestedHops());

    // The added leave goes before the outer try's handler, so every later instruction moves down by one.
    internal static LeavePlacement NestedPlacement() => new(
        new Dictionary<int, ChainStep[]> { [4] = [new ChainStep(0, 5)] },
        new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 2, [3] = 3, [4] = 5, [5] = 6, [6] = 7 },
        new Dictionary<ChainStep, int> { [new ChainStep(0, 5)] = 4 },
        new Dictionary<int, int> { [4] = 4 },
        7);

    // try { try { leave a } catch { pop; leave b } } finally { endfinally } a: ret b: ret
    internal static readonly ImmutableArray<CilInstruction> TwoTargets =
    [
        At(0, CilOperation.Leave, 4),
        At(1, CilOperation.Pop),
        At(2, CilOperation.Leave, 5),
        At(3, CilOperation.EndFinally),
        At(4, CilOperation.Return),
        At(5, CilOperation.Return),
    ];

    internal static readonly ImmutableArray<CilExceptionRegion> TwoTargetsRegions = [Catch(0, 1, 1, 2), Finally(0, 3, 3, 1)];

    internal static readonly ExceptionScopes TwoTargetsScopes = new(
        [new(0, 3), new(0, 1), new(1, 3), new(3, 4)],
        [-1, 0, 0, -1],
        [0, 1, 1, 0]);

    // try { try { leave after } catch { pop; leave after } try { nop; leave next } finally { endfinally }
    //   next: leave after } finally { endfinally } after: ret
    internal static readonly ImmutableArray<CilInstruction> LaterGroup =
    [
        At(0, CilOperation.Leave, 8),
        At(1, CilOperation.Pop),
        At(2, CilOperation.Leave, 8),
        At(3, CilOperation.Nop),
        At(4, CilOperation.Leave, 6),
        At(5, CilOperation.EndFinally),
        At(6, CilOperation.Leave, 8),
        At(7, CilOperation.EndFinally),
        At(8, CilOperation.Return),
    ];

    internal static readonly ImmutableArray<CilExceptionRegion> LaterGroupRegions =
        [Catch(0, 1, 1, 2), Finally(3, 2, 5, 1), Finally(0, 7, 7, 1)];

    internal static readonly ExceptionScopes LaterGroupScopes = new(
        [new(0, 7), new(0, 1), new(1, 3), new(3, 5), new(5, 6), new(7, 8)],
        [-1, 0, 0, 0, 0, -1],
        [0, 1, 1, 1, 1, 0]);

    internal static IReadOnlyDictionary<int, LeaveExit> LaterGroupExits() => new Dictionary<int, LeaveExit>
    {
        [0] = new([1, 0], 8),
        [2] = new([2, 0], 8),
    };

    internal static IReadOnlyDictionary<ScopeRange, int> LaterGroupEnds() => new Dictionary<ScopeRange, int>
    {
        [new(0, 1)] = 3,
        [new(1, 3)] = 3,
        [new(3, 5)] = 6,
        [new(5, 6)] = 6,
        [new(0, 7)] = 8,
        [new(7, 8)] = 8,
    };
}
