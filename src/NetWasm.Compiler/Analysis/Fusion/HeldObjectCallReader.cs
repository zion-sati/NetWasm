// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A load that uses the object is proven to find one, and its class is the one the method makes. The object's own local can't
// say so in a handler: an exception may come from before the object was made, and only the test of the held local tells.
internal sealed class HeldObjectCallReader(
    INonFallthroughEntryFinder entries,
    ICalledMethodResolver calledMethods,
    IExactTargetResolver targets) : IHeldObjectCallReader
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IExactTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public IReadOnlyDictionary<int, MethodInstanceModel> Read(CilMethodBody body, NullOrObjectLocal local)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(local);
        var entered = _entries.Find(body);
        var calls = new Dictionary<int, MethodInstanceModel>();
        foreach (var call in local.Objects.Select(static load => load + 1))
        {
            if (body.Instructions[call] is { Operation: CilOperation.CallVirtual } instruction && !entered.Contains(instruction.Offset) &&
                _calledMethods.Resolve(instruction) is { ArgumentCount: 1, Definition.IsVirtual: true } declared &&
                _targets.Resolve(declared, local.Type) is { } target)
            {
                calls.Add(call, target);
            }
        }
        return calls;
    }
}
