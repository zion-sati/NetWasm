// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// What a method had before stays listed. Writing one again that needs no case for a type changes nothing.
internal sealed class WrittenCasePlacer(ITypeCaseReader cases) : IWrittenCasePlacer
{
    private readonly ITypeCaseReader _cases = cases ?? throw new ArgumentNullException(nameof(cases));

    public KeptCompilation Place(KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(metadata);
        if (kept.Facts.PatchLedger is not { } ledger) return kept;
        var found = _cases.Read(written.Analyzed.Methods.Select(static method => method.Body), written.Analyzed.Sites.DispatchCallSites, metadata);
        var known = kept.Plans.Program.TypeCases.Concat(ledger.TypeCases).SelectMany(Names).ToHashSet();
        ImmutableArray<UnitTypeCases> added = [.. found.Where(cases => Names(cases).Any(name => !known.Contains(name)))];
        return added.IsEmpty ? kept : kept with { Facts = kept.Facts with { PatchLedger = ledger with { TypeCases = ledger.TypeCases.AddRange(added) } } };
    }

    // A shared dispatch function's cases belong to no method.
    private static IEnumerable<(UnitTypeCaseReason Reason, string Declaration, EntityKey? Enum, string Method)> Names(UnitTypeCases cases)
    {
        var declaration = cases.Declaration is { } called
            ? $"{called.Definition}:{called.DeclaringType.CanonicalName}<{string.Join(',', called.MethodArguments.Select(static type => type.CanonicalName))}>"
            : "";
        return cases.Methods.Select(static method => $"{method.Definition}:{Convert.ToHexString(method.Encoding)}").DefaultIfEmpty("").Select(method => (cases.Reason, declaration, cases.Enum, method));
    }
}
