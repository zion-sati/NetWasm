// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A virtual call that structs or enums answer has their comparisons, and what System.Enum answers, in its place. A program with such
/// a call of the same method has all that those call, and what a type that an edit adds needs comes with the edit (NewReceiverRoundRunner).
/// </summary>
internal sealed class ComparedDispatchItemReader(IStructComparisonResolverFactory comparisons, IEnumAnswerReader enums, IProgramItemHasher hasher) : IHeldItemReader
{
    private readonly IStructComparisonResolverFactory _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IEnumAnswerReader _enums = enums ?? throw new ArgumentNullException(nameof(enums));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        var comparisons = _comparisons.Create(metadata.Intrinsics);
        var inPlace = program.TypeCases.Where(static cases => cases is { Reason: UnitTypeCaseReason.VirtualCall, Declaration: not null })
            .Select(static cases => cases.Declaration!.Definition).ToHashSet();
        var calls = analysis.Instructions.CallSites.ToLookup(static site => site.Key.InstructionOffset);
        return analysis.Instructions.Dispatches.Select(static dispatch => (dispatch.Key, dispatch.Declaration))
            .Where(dispatch => dispatch.Declaration.Operation == CilOperation.CallVirtual && inPlace.Contains(dispatch.Declaration.Declaration.Definition.Key))
            .Where(dispatch =>
            {
                var others = sites.DispatchCallSites[dispatch.Key].Targets.Select(static target => target.Method).Where(method => comparisons.Resolve(method) is null && _enums.Read(method, metadata.Intrinsics) is null).ToArray();
                return others.Length < sites.DispatchCallSites[dispatch.Key].Targets.Length &&
                    others.All(method => program.Has(method.Definition.Key, method.IsConstructed ? method : null));
            })
            .SelectMany(dispatch => calls[dispatch.Declaration.IlOffset].Select(site => _hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site)))
                .Prepend(_hasher.Hash(ProgramItemKinds.Dispatches, ProgramItemNames.Of(dispatch.Declaration))));
    }
}
