// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// What a callee keeps depends only on the callee and the argument, so it is found once a compile. One the compiler answers
// for itself and one without a body to read keep the address. A method keeps what a method it passes the address on to
// keeps, so the answers go from each that keeps it itself to those that call it, and are the same whichever is asked first.
internal sealed class CalleeKeptAddressReader(
    ICalleeMethodBodyReader bodies,
    IRuntimeIntrinsicRegistry intrinsics,
    IStructFieldUseReader uses,
    IArgumentTypeReader argumentTypes) : ICalleeKeptAddressReader
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IStructFieldUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IArgumentTypeReader _argumentTypes = argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));
    private readonly ConcurrentDictionary<(string Callee, int Argument), bool> _answers = new();

    public bool Keeps(MethodInstanceModel callee, int argument)
    {
        ArgumentNullException.ThrowIfNull(callee);
        if (_answers.TryGetValue((callee.CanonicalName, argument), out var known)) return known;
        var keepers = new HashSet<(string, int)>();
        var callers = new Dictionary<(string, int), List<(string, int)>>();
        var unread = new Stack<(MethodInstanceModel Callee, int Argument)>([(callee, argument)]);
        var read = new HashSet<(string, int)>();
        while (unread.TryPop(out var next))
        {
            var key = (next.Callee.CanonicalName, next.Argument);
            if (!read.Add(key)) continue;
            if (_answers.TryGetValue(key, out var answered))
            {
                if (answered) keepers.Add(key);
                continue;
            }
            if (Uses(next.Callee, next.Argument) is not { } passed)
            {
                keepers.Add(key);
                continue;
            }
            foreach (var use in passed)
            {
                var target = (use.Callee!.CanonicalName, use.Argument);
                if (!callers.TryGetValue(target, out var calling)) callers.Add(target, calling = []);
                calling.Add(key);
                unread.Push((use.Callee, use.Argument));
            }
        }
        Spread(keepers, callers);
        foreach (var key in read) _answers.TryAdd(key, keepers.Contains(key));
        return keepers.Contains((callee.CanonicalName, argument));
    }

    private static void Spread(HashSet<(string, int)> keepers, Dictionary<(string, int), List<(string, int)>> callers)
    {
        var pending = new Stack<(string, int)>(keepers);
        while (pending.TryPop(out var keeper))
        {
            foreach (var caller in callers.GetValueOrDefault(keeper, []))
            {
                if (keepers.Add(caller)) pending.Push(caller);
            }
        }
    }

    // The calls the callee passes the argument on to; null when it keeps the argument itself.
    private ImmutableArray<StructFieldUse>? Uses(MethodInstanceModel callee, int argument)
    {
        if (_intrinsics.TryGetIntrinsic(callee.Definition.Key, out _) || !callee.Definition.HasManagedBody ||
            _argumentTypes.Read(callee, argument)?.Unmodified() is not { StackKind: CliValueKind.ManagedAddress, ElementType: { } addressed } ||
            !_bodies.TryReadMethodBody(callee, out var body) || Replaces(body, argument))
        {
            return null;
        }
        var uses = _uses.Read(body, CilOperation.LoadArgument, new Dictionary<int, CliTypeIdentity> { [argument] = addressed });
        return uses.Any(static use => use.Kind == StructFieldUseKind.Kept)
            ? null
            : [.. uses.Where(static use => use.Kind == StructFieldUseKind.Passed)];
    }

    // Whether the argument may hold another address than the one passed, or give the one passed to a reader not followed.
    private static bool Replaces(CilMethodBody body, int argument) => body.Instructions.Any(instruction => instruction is
    {
        Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress,
        Operand: CilOperand.Index { Value: var stored },
    } && stored == argument);
}
