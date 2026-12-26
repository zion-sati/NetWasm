// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace NetWasm.Compiler.ControlFlow;

// The last results, each in a place its source's identity picks, until another source takes the place: a few of them serve
// rules that run one after another over the same object, and no more than that is kept alive. Threads that race for a place
// find a result twice, which is only slower. The sources and results do not change once made.
internal sealed class RecentResults<TSource, TResult> : IRecentResults<TSource, TResult>
    where TSource : class
    where TResult : class
{
    internal const int Places = 256;

    private readonly Found?[] _places = new Found?[Places];

    public TResult Get(TSource source, Func<TSource, TResult> find)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(find);
        ref var place = ref _places[(uint)RuntimeHelpers.GetHashCode(source) % Places];
        if (Volatile.Read(ref place) is { } recent && ReferenceEquals(recent.Source, source)) return recent.Result;
        var result = find(source);
        Volatile.Write(ref place, new(source, result));
        return result;
    }

    private sealed record Found(TSource Source, TResult Result);
}
