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
    public CutoffFinding<WrittenMethod[]> Find(IReadOnlyCollection<EntityKey> edited, KeptCompilation kept, EarlyCutoffRequest request,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        // The functions earlier edits added are in the last compile's module, but in none of its whole-program facts. Kept
        // facts read a missing instance as an empty one.
        var added = kept.Facts.PatchLedger?.Functions ?? [];
        // The program has methods by the hundred thousand, of which these are the few that matter here.
        var looked = edited.ToHashSet();
        var instances = kept.Plans.Program.PatchableInstances.Concat(added.Where(static function => function.Instance is { Length: > 0 })
            .Select(static function => new UnitMethodInstance(function.Method.Definition, function.Instance!))).Where(instance => looked.Contains(instance.Definition)).ToLookup(static instance => instance.Definition);
        var own = request.Inputs.Previous.Contributions.Values.Select(static method => new EntityKey(new(method.Assembly), method.Token))
            .Concat(added.Select(static function => function.Method.Definition)).Where(looked.Contains).ToHashSet();
        var readSince = kept.Facts.PatchLedger?.ReadMethods ?? [];
        var solution = request.Options.HotReloadAssemblies;
        var found = new List<WrittenMethod>();
        foreach (var key in edited)
        {
            if (instances.Contains(key))
                found.AddRange(instances[key].Select(instance => new WrittenMethod(key, UnitMethodInstanceCodec.Decode(instance, metadata.Methods, metadata.Fields))));
            else if (own.Contains(key))
                found.Add(new(key));
            // Whatever uses its class runs a static constructor, without a call of it: so an edit that brings one is never left out.
            else if (metadata.Methods.GetMethod(key) is { Name: ".cctor" } constructor)
                return Blocked(constructor, "whatever uses its class runs it");
            // Nobody holds what a method does whose code nobody read. An edit that calls it compiles it, as it is then. The last
            // compile lists what it read of the solution only, so any method of a library may have been read.
            else if (kept.Plans.Program.ReadMethods is not { } read || read.Contains(key) || readSince.Contains(key) || !solution.Contains(key.Assembly.Name))
                return Blocked(metadata.Methods.GetMethod(key), "may have read it for a caller");
        }
        return found.ToArray();

        CutoffFinding<WrittenMethod[]> Blocked(MethodDefinitionModel method, string reason) =>
            CutoffFinding<WrittenMethod[]>.Blocked($"the last build has no code for the changed method {metadata.Symbols.Format(method)}, and {reason}");
    }
}
