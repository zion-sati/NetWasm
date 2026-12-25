// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedByRefEffectsReader(
    IManagedByRefMethodSummarizerFactory summarizers) : IEditedByRefEffectsReader
{
    private readonly IManagedByRefMethodSummarizerFactory _summarizers = summarizers ?? throw new ArgumentNullException(nameof(summarizers));

    // An edited method's effects may differ where they read their own through a cycle, or come out other than before.
    public CutoffFinding<EditedByRefEffects> Read(WrittenMethods written, UnitProgramFacts program, ProgramMetadataServices metadata,
        IReplaceableMethodClassifier replaceable)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        var summarizer = _summarizers.Create(metadata.Methods, metadata.Intrinsics, replaceable);
        var identities = program.DirectMethods.Values.Concat(program.ConstructedMethods).ToHashSet(StringComparer.Ordinal);
        var effects = ImmutableDictionary.CreateBuilder<string, ManagedByRefMethodEffects>(StringComparer.Ordinal);
        foreach (var method in written.Analyzed.Methods)
        {
            var name = method.Method.CanonicalName;
            // One an edit added has those its callers assume (IAppendedByRefEffectsReader).
            if (written.Appended.ContainsKey(name))
            {
                effects[name] = program.ByRefEffects[name];
                continue;
            }
            var summary = summarizer.Summarize(new(name, method.Body, identities, program.DirectMethods,
                program.ByRefEffects, written.Analyzed.Sites.DispatchCallSites));
            if (!Same(summary.Effects, program.ByRefEffects.GetValueOrDefault(name) ?? ManagedByRefMethodEffects.Empty))
                return CutoffFinding<EditedByRefEffects>.Blocked($"{name} changed its by-ref effects");
            if (ByRefCallGraph.Reaches(summary.Callees, name, program.ByRefCallees))
                return CutoffFinding<EditedByRefEffects>.Blocked($"{name} reads its by-ref effects back through a call cycle");
            effects[name] = summary.Effects;
        }
        return new EditedByRefEffects(effects.ToImmutable());
    }

    private static bool Same(ManagedByRefMethodEffects now, ManagedByRefMethodEffects before) =>
        now.WrittenArguments.SetEquals(before.WrittenArguments) &&
        now.EscapedArguments.SetEquals(before.EscapedArguments) &&
        now.ReturnedArgumentAliases.SetEquals(before.ReturnedArgumentAliases);
}
