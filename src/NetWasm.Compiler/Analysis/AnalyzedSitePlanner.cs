// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>The dispatch and type-test sites of methods analyzed alone.</summary>
internal sealed record AnalyzedSites(
    ImmutableDictionary<string, DispatchCallSiteModel> DispatchCallSites,
    ImmutableDictionary<string, TypeTestSiteModel> TypeTestSites)
{
    // Every target of each method the analyzed ones call virtually, whatever bounds a site's receivers, by the method's name:
    // what its shared dispatch function serves. Only a program a patch may add types to has them (ProgramTypesPolicy.Open).
    public ImmutableDictionary<string, ImmutableArray<DispatchTargetModel>> DeclarationTargets { get; init; } =
        ImmutableDictionary<string, ImmutableArray<DispatchTargetModel>>.Empty;
}

internal interface IAnalyzedSitePlanner
{
    // The sites of the analyzed methods, resolved against the types a whole program
    // allocates as that program's closure resolves them.
    AnalyzedSites Plan(IReadOnlyCollection<ReachableMethodAnalysis> analyses, IReadOnlyCollection<CliTypeIdentity> allocatedTypes);
}

internal sealed class AnalyzedSitePlanner(
    ISlotTargetFinder slots,
    IDispatchSiteTargetSelector siteTargets,
    ITypeTestPlanner typeTests,
    ISharedObjectDispatchResolver sharedObjectBodies,
    ISharedObjectCallClassifier sharedObjectCalls,
    ProgramTypesPolicy programTypes) : IAnalyzedSitePlanner
{
    public AnalyzedSites Plan(IReadOnlyCollection<ReachableMethodAnalysis> analyses, IReadOnlyCollection<CliTypeIdentity> allocatedTypes)
    {
        ArgumentNullException.ThrowIfNull(analyses);
        ArgumentNullException.ThrowIfNull(allocatedTypes);
        var open = programTypes == ProgramTypesPolicy.Open;
        ReachabilityDispatch[] sites = [.. analyses.SelectMany(static analysis => analysis.Instructions.Dispatches)];
        // Each site's targets are from its slot use's.
        var targets = slots.Find(sites, allocatedTypes);
        var dispatch = ImmutableDictionary.CreateBuilder<string, DispatchCallSiteModel>(StringComparer.Ordinal);
        foreach (var (key, declaration) in sites)
        {
            var served = targets.GetValueOrDefault(new(declaration.Operation, declaration.Declaration.CanonicalName), []);
            var selected = siteTargets.Select(declaration.ReceiverBound, served);
            dispatch[key] = new(declaration.Caller, declaration.IlOffset, declaration.Declaration, selected)
            {
                SharesObjectDispatch = sharedObjectCalls.Shares(declaration, selected, sharedObjectBodies.Resolve(declaration.Declaration)),
                SlotUnimplemented = served.IsEmpty,
                OpenReceivers = open,
            };
        }
        // A method no allocated type has an override of has no slot use above, and no target.
        var called = sites.Where(site => open && site.Declaration.Operation == CilOperation.CallVirtual)
            .Select(static site => site.Declaration.Declaration.CanonicalName).Distinct(StringComparer.Ordinal);
        return new(dispatch.ToImmutable(), typeTests.Build(analyses.Select(analysis => analysis.Body), allocatedTypes))
        {
            DeclarationTargets = called.ToImmutableDictionary(static name => name,
                name => targets.GetValueOrDefault(new(CilOperation.CallVirtual, name), []), StringComparer.Ordinal),
        };
    }
}
