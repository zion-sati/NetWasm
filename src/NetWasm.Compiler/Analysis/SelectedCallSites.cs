// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The calls in a method's body whose called method the selector picks, in instruction order, found once for each body
// a method has. A reduction reads every body of the program in each round of each closure, and a body changes only where
// a round rewrote it, so a body read again costs one lookup: on the issue-253 SampleApp the run-time attribute query and
// member lookup reductions each scanned all of its 184,000 bodies in each of its ten closures (about 0.4 s a closure
// each on the M1) for the eight that hold such a call. The selector must answer from the called method alone.
internal sealed class SelectedCallSites(ICalledMethodResolver calls, Func<MethodInstanceModel, bool> select)
{
    private readonly Dictionary<string, (CilMethodBody Body, ImmutableArray<SelectedCall> Calls)> _found =
        new(StringComparer.Ordinal);

    internal ImmutableArray<SelectedCall> Of(string method, CilMethodBody body)
    {
        if (_found.TryGetValue(method, out var found) && ReferenceEquals(found.Body, body)) return found.Calls;
        var selected = ImmutableArray.CreateBuilder<SelectedCall>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
                calls.Resolve(instruction) is { } called && select(called))
            {
                selected.Add(new SelectedCall(instruction, index, called));
            }
        }
        var result = selected.DrainToImmutable();
        _found[method] = (body, result);
        return result;
    }
}

// A call instruction, its index in the body and the method it calls.
internal readonly record struct SelectedCall(CilInstruction Instruction, int Index, MethodInstanceModel Method);
