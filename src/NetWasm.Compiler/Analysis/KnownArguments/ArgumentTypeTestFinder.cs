// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The tests of the kinds given. Memoized for the compile. Callees that pass the value round a cycle reach the same
// tests, so the walk is Tarjan's over strongly connected components: each argument is visited once, whatever calls ask
// and in whatever order.
internal sealed class ArgumentTypeTestFinder(
    ICalleeArgumentUseReader uses,
    IKnownArgumentCopyClassifier copies,
    params KnownArgumentUseKind[] kinds) : IArgumentTypeTestFinder
{
    private readonly ICalleeArgumentUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IKnownArgumentCopyClassifier _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly KnownArgumentUseKind[] _kinds = kinds ?? throw new ArgumentNullException(nameof(kinds));
    private readonly ConcurrentDictionary<(string Callee, int Argument), ImmutableArray<CliTypeIdentity>> _tests = new();

    public ImmutableArray<CliTypeIdentity> Find(MethodInstanceModel callee, int argument)
    {
        ArgumentNullException.ThrowIfNull(callee);
        if (!_copies.Copies(callee))
        {
            return [];
        }
        if (_tests.TryGetValue((callee.CanonicalName, argument), out var known))
        {
            return known;
        }
        Visit(callee, argument, new());
        return _tests[(callee.CanonicalName, argument)];
    }

    // Returns the lowest order among the arguments still open that this one reaches.
    private int Visit(MethodInstanceModel callee, int argument, Walk walk)
    {
        var key = (callee.CanonicalName, argument);
        var order = walk.Order.Count;
        var lowest = order;
        walk.Order.Add(key, order);
        walk.Open.Push(key);
        var tests = new SortedDictionary<string, CliTypeIdentity>(StringComparer.Ordinal);
        walk.Tests.Add(key, tests);
        foreach (var use in _uses.Read(callee, argument))
        {
            if (_kinds.Contains(use.Kind))
            {
                // A call on the argument names no type to test it for: the method's own stands for it.
                var type = use.Tested ?? use.Callee!.DeclaringType;
                tests[type.CanonicalName] = type;
            }
            else if (use.Kind == KnownArgumentUseKind.PassedOn && _copies.Copies(use.Callee!))
            {
                var next = (use.Callee!.CanonicalName, use.CalleeArgument);
                if (!_tests.ContainsKey(next))
                {
                    lowest = Math.Min(lowest, walk.Order.TryGetValue(next, out var open) ? open : Visit(use.Callee, use.CalleeArgument, walk));
                }
                if (_tests.TryGetValue(next, out var passed))
                {
                    foreach (var test in passed) tests[test.CanonicalName] = test;
                }
            }
        }
        if (lowest == order)
        {
            Close(key, walk);
        }
        return lowest;
    }

    // The arguments opened since the first of a component are the rest of it, and all reach what any of them tests.
    private void Close((string, int) first, Walk walk)
    {
        var tests = new SortedDictionary<string, CliTypeIdentity>(StringComparer.Ordinal);
        List<(string, int)> members = [];
        (string, int) member;
        do
        {
            member = walk.Open.Pop();
            members.Add(member);
            foreach (var (name, test) in walk.Tests[member]) tests[name] = test;
        }
        while (member != first);
        ImmutableArray<CliTypeIdentity> found = [.. tests.Values];
        foreach (var closed in members) _tests.TryAdd(closed, found);
    }

    private sealed class Walk
    {
        internal Dictionary<(string, int), int> Order { get; } = [];

        internal Stack<(string, int)> Open { get; } = [];

        internal Dictionary<(string, int), SortedDictionary<string, CliTypeIdentity>> Tests { get; } = [];
    }
}
