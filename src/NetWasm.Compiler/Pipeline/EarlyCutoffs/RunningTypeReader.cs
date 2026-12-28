// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An edit may have removed a type. Objects of it may be in the program still, for a virtual call to reach, but nothing can
// say any more what overrides they have, nor those of an iterator, a state machine or an anonymous type. The closure of a
// removed lambda only its delegates reach, whose functions the program keeps (KeptDelegateTargetEmitter).
internal sealed class RunningTypeReader(IRemovedTypeFinderFactory removed) : IRunningTypeReader
{
    private readonly IRemovedTypeFinderFactory _removed = removed ?? throw new ArgumentNullException(nameof(removed));

    public CutoffFinding<IReadOnlyCollection<CliTypeIdentity>> Read(UnitProgramFacts program, EarlyCutoffRequest request)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(request);
        var removed = _removed.Create(request);
        var types = new List<CliTypeIdentity>();
        foreach (var type in program.AllocatedTypes)
        {
            if (removed.Find(type) is not { } gone) types.Add(type);
            else if (!IsClosure(gone)) return CutoffFinding<IReadOnlyCollection<CliTypeIdentity>>.Blocked($"{gone} is gone");
        }
        return types;
    }

    // A lambda's class, `<>c` or `<>c__DisplayClass`.
    private static bool IsClosure(CliTypeIdentity type) => type.FullName![(type.FullName!.LastIndexOfAny(['+', '.']) + 1)..].StartsWith("<>c", StringComparison.Ordinal);
}
