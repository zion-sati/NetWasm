// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Calls of one method, whatever the receiver: none that its receiver's type decides, and none of a generic method's definition.
internal sealed class DirectlyCalledMethodReader(IProgramItemHasher hasher) : ICalledMethodReader
{
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<CalledMethod> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(metadata);
        var facts = analysis.Instructions;
        var called = facts.Methods.Where(static method => IsCall(method.Operation))
            .Select(method => (Virtual: method.Operation == CilOperation.CallVirtual, method.Method.Definition, Constructed: Constructed(method.Method),
                Item: _hasher.Hash(ProgramItemKinds.CalledMethods, ProgramItemNames.Of(method))));
        var named = facts.Entities.Where(static entity => IsCall(entity.Operation))
            .Select(entity => (Virtual: entity.Operation == CilOperation.CallVirtual, Definition: metadata.Methods.GetMethod(entity.Entity), Constructed: (MethodInstanceModel?)null,
                Item: _hasher.Hash(ProgramItemKinds.NamedEntities, ProgramItemNames.Of(entity))));
        var direct = facts.CallSites.Where(static site => site is
        {
            Operation: ManagedCallOperation.Direct or ManagedCallOperation.Virtual or ManagedCallOperation.Construct,
            ConstrainedType: null,
        })
            .Select(site => (Virtual: site.Operation == ManagedCallOperation.Virtual, site.Target.Definition, Constructed: Constructed(site.Target),
                Item: _hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site))));
        return called.Concat(named).Concat(direct)
            .Where(static call => (call.Definition.GenericArity == 0 || call.Constructed is not null) && !(call.Virtual && call.Definition.IsVirtual))
            .Select(static call => new CalledMethod(call.Item, call.Definition, call.Constructed));
    }

    private static MethodInstanceModel? Constructed(MethodInstanceModel method) => method.IsConstructed ? method : null;

    private static bool IsCall(CilOperation operation) =>
        operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject;
}
