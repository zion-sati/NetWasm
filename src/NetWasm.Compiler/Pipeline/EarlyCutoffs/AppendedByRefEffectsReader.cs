// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Anything, whatever assembly the method is of: a later edit may write its code again, and does not compile its callers.
internal sealed class AppendedByRefEffectsReader(IManagedByRefMethodSummarizerFactory summarizers) : IAppendedByRefEffectsReader
{
    private readonly IManagedByRefMethodSummarizerFactory _summarizers = summarizers ?? throw new ArgumentNullException(nameof(summarizers));

    public ImmutableDictionary<string, ManagedByRefMethodEffects> Read(WrittenMethods written, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        if (written.Appended.IsEmpty) return ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty;
        var summarizer = _summarizers.Create(metadata.Methods, metadata.Intrinsics, ReplaceableMethodClassifierFactory.Create(new PatchableAssemblies(
            written.Appended.Values.Select(static method => method.Definition.Assembly.Name).ToImmutableHashSet(StringComparer.Ordinal))));
        return written.Analyzed.Methods.Where(method => written.Appended.ContainsKey(method.Method.CanonicalName)).ToImmutableDictionary(
            static method => method.Method.CanonicalName,
            method => summarizer.Summarize(new(method.Method.CanonicalName, method.Body, ImmutableHashSet<string>.Empty, program.DirectMethods,
                program.ByRefEffects, written.Analyzed.Sites.DispatchCallSites)).Effects,
            StringComparer.Ordinal);
    }
}
