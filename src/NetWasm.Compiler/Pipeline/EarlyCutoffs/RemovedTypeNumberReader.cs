// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class RemovedTypeNumberReader : IRemovedTypeNumberReader
{
    public IReadOnlySet<int> Read(MetadataCompilationSnapshot metadata, UnitProgramFacts program, ProgramNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(numbers);
        if (metadata.RemainingTypes.Count == 0) return FrozenSet<int>.Empty;
        var gone = metadata.Types.Where(type => metadata.RemainingTypes.Contains(type.Key)).Select(static type => (type.Key.Assembly.Name, type.FullName)).ToHashSet();
        return program.RuntimeTypes.Concat(program.AllocatedTypes).Where(type => Names(type, gone) && numbers.Types.ContainsKey(type.CanonicalName))
            .Select(type => numbers.Types[type.CanonicalName].TypeId).ToHashSet();
    }

    private static bool Names(CliTypeIdentity type, HashSet<(string Assembly, string Name)> gone) =>
        type.Shape == CliTypeShape.Named && gone.Contains((type.Assembly!.Value.Name, type.FullName!)) ||
        type.ElementType is { } element && Names(element, gone) || type.Components.Any(component => Names(component, gone));
}
