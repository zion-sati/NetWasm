// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An edit may have removed a type. Objects of it may be in the program still, for a virtual call to reach, but nothing can
// say any more what overrides they have, nor those of an iterator, a state machine or an anonymous type. The closure of a
// removed lambda only its delegates reach, whose functions the program keeps (KeptDelegateTargetEmitter).
internal sealed class RunningTypeReader : IRunningTypeReader
{
    public CutoffFinding<IReadOnlyCollection<CliTypeIdentity>> Read(UnitProgramFacts program, EarlyCutoffRequest request)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(request);
        var edited = request.Options.HotReloadAssemblies.ToHashSet(StringComparer.Ordinal);
        var defined = request.Metadata.Types.Where(type => edited.Contains(type.Key.Assembly.Name))
            .Select(static type => (type.Key.Assembly.Name, type.FullName)).ToHashSet();
        var types = new List<CliTypeIdentity>();
        foreach (var type in program.AllocatedTypes)
        {
            if (Removed(type) is not { } removed) types.Add(type);
            else if (!IsClosure(removed)) return CutoffFinding<IReadOnlyCollection<CliTypeIdentity>>.Blocked($"{removed} is gone");
        }
        return types;

        // The first definition the type is made of that its assembly no longer has.
        CliTypeIdentity? Removed(CliTypeIdentity type) => type switch
        {
            { Shape: CliTypeShape.Named } => edited.Contains(type.Assembly!.Value.Name) && !defined.Contains((type.Assembly!.Value.Name, type.FullName!)) ? type : null,
            { Shape: CliTypeShape.GenericInstantiation } => type.Components.Prepend(type.ElementType!).Select(Removed).FirstOrDefault(static found => found is not null),
            _ => type.Components.Select(Removed).FirstOrDefault(static found => found is not null),
        };
    }

    // A lambda's class, `<>c` or `<>c__DisplayClass`.
    private static bool IsClosure(CliTypeIdentity type) => type.FullName![(type.FullName!.LastIndexOfAny(['+', '.']) + 1)..].StartsWith("<>c", StringComparison.Ordinal);
}
