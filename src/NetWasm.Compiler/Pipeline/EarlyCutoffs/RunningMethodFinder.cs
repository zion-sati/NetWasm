// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class RunningMethodFinder : IRunningMethodFinder
{
    public CutoffFinding<WrittenMethod[]> Find(IReadOnlyCollection<EntityKey> edited, KeptCompilation kept, CompilationInputs previous,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(metadata);
        // The functions earlier edits added are in the last compile's module, but in none of its whole-program facts. Kept
        // facts read a missing instance as an empty one.
        var added = kept.Facts.PatchLedger?.Functions ?? [];
        var instances = kept.Plans.Program.PatchableInstances.Concat(added.Where(static function => function.Instance is { Length: > 0 })
            .Select(static function => new UnitMethodInstance(function.Method.Definition, function.Instance!))).ToLookup(static instance => instance.Definition);
        var own = previous.Contributions.Values.Select(static method => (method.Assembly, method.Token))
            .Concat(added.Select(static function => (function.Method.Definition.Assembly.Name, function.Method.Definition.MetadataToken))).ToHashSet();
        var found = new List<WrittenMethod>();
        foreach (var key in edited)
        {
            if (instances.Contains(key))
                found.AddRange(instances[key].Select(instance => new WrittenMethod(key, UnitMethodInstanceCodec.Decode(instance, metadata.Methods, metadata.Fields))));
            else if (own.Contains((key.Assembly.Name, key.MetadataToken)))
                found.Add(new(key));
            else
                return CutoffFinding<WrittenMethod[]>.Blocked($"{metadata.Symbols.Format(metadata.Methods.GetMethod(key))} is no method of the program's own, and its callers may hold what it does");
        }
        return found.ToArray();
    }
}
