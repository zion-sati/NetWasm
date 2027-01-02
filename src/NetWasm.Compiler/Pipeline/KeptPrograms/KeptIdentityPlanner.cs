// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>
/// A program that was kept itself adds what the edited methods name to what was named then. A name that nothing uses any more
/// answers no question, so it may stay.
/// </summary>
internal sealed class KeptIdentityPlanner : IKeptIdentityPlanner
{
    public UnitQueryIdentities Plan(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values);
        if (program.KeptIdentities is not { } kept) return UnitQueryIdentities.Of(bodies);
        var added = UnitQueryIdentities.Of(bodies.Where(static body => body.WasRead));
        return new(With(kept.Types, added.Types), With(kept.Fields, added.Fields), With(kept.Methods, added.Methods));
    }

    private static Dictionary<string, T> With<T>(IReadOnlyDictionary<string, T> kept, IReadOnlyDictionary<string, T> added)
    {
        var all = new Dictionary<string, T>(kept, StringComparer.Ordinal);
        foreach (var (name, item) in added) all.TryAdd(name, item);
        return all;
    }
}
