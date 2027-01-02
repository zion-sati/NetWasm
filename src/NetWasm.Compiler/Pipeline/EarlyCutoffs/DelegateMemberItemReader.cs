// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// What makes a delegate, calls one, and makes another delegate of its Invoke. A constructor of a delegate type is part of the code that
/// calls it, and a type whose Invoke the program has no function for gets one with the edit (InvokedDelegatePlacer).
/// </summary>
internal sealed class DelegateMemberItemReader(IInvokedDelegateReaderFactory invoked, IProgramItemHasher hasher) : IHeldItemReader
{
    private readonly IInvokedDelegateReaderFactory _invoked = invoked ?? throw new ArgumentNullException(nameof(invoked));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(metadata);
        var invokes = _invoked.Create(metadata.Types, metadata.Methods, metadata.TypeClassifier).Read(analysis.Body.Body.Instructions)
            .Select(static invoke => invoke.CanonicalName).ToHashSet(StringComparer.Ordinal);
        return analysis.Instructions.CallSites.Where(site => site.Operation switch
            {
                ManagedCallOperation.Construct => metadata.TypeClassifier.IsDelegateType(site.Target.Definition.DeclaringType),
                ManagedCallOperation.LoadVirtualFunction => false,
                _ => invokes.Contains(site.Target.CanonicalName),
            }).Select(site => _hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site)))
            .Concat(analysis.Instructions.CallableMethods.Select(static method => method.CanonicalName).Where(invokes.Contains)
                .Select(method => _hasher.Hash(ProgramItemKinds.CallableMethods, method)));
    }
}
