// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A program has functions for the types whose delegates its code calls. The first call of another one, whether the edit adds the type or
// not, brings its two, after the functions of the edit's methods.
internal sealed class InvokedDelegatePlacer(IAppendedMethodPlacer methods, IInvokedDelegateReaderFactory invoked, IAppendedDelegateJoiner joiner) : IAppendedMethodPlacer
{
    private readonly IAppendedMethodPlacer _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IInvokedDelegateReaderFactory _invoked = invoked ?? throw new ArgumentNullException(nameof(invoked));
    private readonly IAppendedDelegateJoiner _joiner = joiner ?? throw new ArgumentNullException(nameof(joiner));

    public CutoffFinding<KeptCompilation> Place(KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(metadata);
        var placed = _methods.Place(kept, written, metadata);
        if (!placed.Holds(out var joined, out _) || joined.Facts.PatchLedger is not { } ledger) return placed;
        var known = joined.Plans.Target.FunctionIndices.DelegateInvokeHelpers;
        var invokes = _invoked.Create(metadata.Types, metadata.Methods, metadata.TypeClassifier).Read(written.Analyzed.Methods.SelectMany(static method => method.Body.Body.Instructions))
            .Where(invoke => !known.ContainsKey(invoke.DeclaringType.CanonicalName)).OrderBy(static invoke => invoke.DeclaringType.CanonicalName, StringComparer.Ordinal).ToArray();
        if (invokes.Length == 0) return placed;
        var (first, next) = (ledger.NextFunction, ledger.NextFunction + 2 * invokes.Length);
        if (next > ledger.EndFunction) return CutoffFinding<KeptCompilation>.Blocked("the room for the functions of edits is full");
        var added = invokes.Select((invoke, position) =>
            new AppendedDelegate(invoke.DeclaringType.CanonicalName, CompiledMethodKey.Of(invoke), first + position, first + invokes.Length + position)).ToArray();
        return joined with
        {
            AppendedFrom = Math.Min(joined.AppendedFrom, first),
            InvokedDelegates = [.. invokes],
            Facts = joined.Facts with
            {
                SlottedFunctions = [.. joined.Facts.SlottedFunctions, .. Enumerable.Range(first, next - first)],
                PatchLedger = ledger with { NextFunction = next, Delegates = [.. ledger.Delegates, .. added] },
            },
            Plans = _joiner.Join(joined.Plans, [.. added]),
        };
    }
}
