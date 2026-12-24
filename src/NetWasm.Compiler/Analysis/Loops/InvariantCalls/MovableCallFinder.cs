// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal sealed class MovableCallFinder(IPureCallResolver pureCalls, ICallWindowFinder windows) : IMovableCallFinder
{
    private readonly IPureCallResolver _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));
    private readonly ICallWindowFinder _windows = windows ?? throw new ArgumentNullException(nameof(windows));

    public ImmutableArray<MovableCall> Find(CallHoistingState state, int jump, int end, HashSet<(bool Argument, int Index)> written)
    {
        // The window of each pure call of the loop, by its index, from the first call on: a call whose arguments hold
        // another takes that window whole instead of walking it again.
        var windows = new Dictionary<int, int?>();
        var movable = ImmutableArray.CreateBuilder<MovableCall>();
        for (var call = jump + 1; call < end; call++)
        {
            if (state.Claimed.Contains(call) || _pureCalls.Resolve(state.Instructions[call]) is not { } target)
            {
                continue;
            }
            var window = _windows.Find(state, jump + 1, call, target.Signature.ParameterTypes.Length, written, windows);
            windows[call] = window;
            if (window is { } first && state.Landed[call + 1] == state.Landed[first + 1]) movable.Add(new(first, call, target));
        }
        return movable.ToImmutable();
    }
}
