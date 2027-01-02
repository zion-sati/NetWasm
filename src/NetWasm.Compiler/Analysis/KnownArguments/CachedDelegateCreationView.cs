// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface ICachedDelegateCreationView
{
    // The body to analyze, not to compile: each cached delegate the body reads, or makes and caches when the cache is
    // null, reads as made afresh, so the value after it is the delegate the body makes. The body itself when it has none.
    CilMethodBody AsCreated(CilMethodBody body);
}

// C# caches a lambda that captures nothing, and a method group, in a static field:
// `ldsfld F; dup; brtrue L; pop; <target>; ldftn M; newobj D::.ctor; dup; stsfld F; L:`. The value at L is the field's
// when it is not null, or the new delegate. When every write of F stores a new D over M (ICachedDelegateFieldClassifier),
// both are a D over M, so the load, test and pop become nops and only the new delegate reaches L. The cache in a closure
// (IClosureDelegateCacheFinder) reads the same way.
internal sealed class CachedDelegateCreationView(
    ICachedDelegateWindowFinder windows,
    ICachedDelegateFieldClassifier cachedFields,
    IClosureDelegateCacheFinder closureCaches,
    ICalledMethodResolver calledMethods,
    INonFallthroughEntryFinder entries) : ICachedDelegateCreationView
{
    private readonly ICachedDelegateWindowFinder _windows = windows ?? throw new ArgumentNullException(nameof(windows));
    private readonly ICachedDelegateFieldClassifier _cachedFields = cachedFields ?? throw new ArgumentNullException(nameof(cachedFields));
    private readonly IClosureDelegateCacheFinder _closureCaches = closureCaches ?? throw new ArgumentNullException(nameof(closureCaches));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody AsCreated(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        CilInstruction[]? created = null;
        IReadOnlySet<int>? entered = null;
        for (var start = 0; start < body.Instructions.Length; start++)
        {
            if (body.Instructions[start].Operation == CilOperation.LoadStaticField &&
                Window(body, start, entered ??= _entries.Find(body)) is { } window)
            {
                created ??= [.. body.Instructions];
                Drop(created, [window.Load, window.Copy, window.Test, window.Drop]);
            }
        }
        foreach (var cache in _closureCaches.Find(body))
        {
            created ??= [.. body.Instructions];
            Drop(created, Enumerable.Range(cache.Start, cache.Creation - cache.Start));
        }
        return created is null ? body : body with { Instructions = [.. created] };
    }

    private static void Drop(CilInstruction[] instructions, IEnumerable<int> positions)
    {
        foreach (var position in positions)
        {
            instructions[position] = instructions[position] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        }
    }

    // The window that starts at `start`, when its field holds only the delegate it makes.
    private CachedDelegateWindow? Window(CilMethodBody body, int start, IReadOnlySet<int> entered) =>
        _windows.Find(body, start, entered) is { } window &&
        _calledMethods.Resolve(body.Instructions[window.Creation]) is { } constructor &&
        _calledMethods.Resolve(body.Instructions[window.Function]) is { } method &&
        _cachedFields.HoldsOnly(body.Instructions[start].Operand, constructor, method)
            ? window
            : null;
}
