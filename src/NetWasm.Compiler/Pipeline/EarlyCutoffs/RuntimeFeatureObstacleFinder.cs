// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.UnusedImports;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A full compile leaves out the parts of the runtime that no function of the finished module names
/// (UnusedRuntimeImportReplacer), and another import stands where theirs were. An edit may be the first to name one, whose
/// number then calls the wrong function, or the last to do so, where a full compile's module has no such part.
/// </summary>
internal sealed class RuntimeFeatureObstacleFinder(IRuntimeImportResolver imports, IImportFeatureReader importFeatures,
    INamedFeatureReader named, IFunctionBodyReader functions) : IRuntimeFeatureObstacleFinder
{
    private readonly IRuntimeImportResolver _imports = imports ?? throw new ArgumentNullException(nameof(imports));
    private readonly IImportFeatureReader _importFeatures = importFeatures ?? throw new ArgumentNullException(nameof(importFeatures));
    private readonly INamedFeatureReader _named = named ?? throw new ArgumentNullException(nameof(named));
    private readonly IFunctionBodyReader _functions = functions ?? throw new ArgumentNullException(nameof(functions));

    public string? Find(KeptCompilation kept, EditedMethodPatch patch)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(patch);
        // The runtime's imports are the first of the module, so each one's number here is its number there.
        var features = _importFeatures.Read(_imports.Resolve(kept.Plans.Target.RuntimeImportSelection));
        var needed = patch.Bodies.Values.Concat(patch.Appended.Select(static function => function.Body))
            .SelectMany(body => _named.Read(body, features)).ToHashSet(StringComparer.Ordinal);
        if (needed.Except(kept.Facts.RuntimeFeatures).Order(StringComparer.Ordinal).FirstOrDefault() is { } added)
            return $"the edit is the first to use {added} of the runtime, which the last compile left out";
        // A program that takes patches has every part, whether or not its code names it.
        if (kept.Facts.PatchLedger is not null || !kept.Facts.RuntimeFeatures.Any(feature => features.Contains(feature) && !needed.Contains(feature))) return null;
        var bodies = _functions.Read(kept.Compile.Module);
        var dropped = patch.Bodies.Keys.SelectMany(position => _named.Read(bodies[position].Span, features)).Except(needed).ToHashSet(StringComparer.Ordinal);
        for (var position = 0; position < bodies.Length && dropped.Count > 0; position++)
        {
            if (!patch.Bodies.ContainsKey(position)) dropped.ExceptWith(_named.Read(bodies[position].Span, features));
        }
        return dropped.Order(StringComparer.Ordinal).FirstOrDefault() is { } removed
            ? $"the edit removes the last use of {removed} of the runtime, which a full compile leaves out"
            : null;
    }
}
