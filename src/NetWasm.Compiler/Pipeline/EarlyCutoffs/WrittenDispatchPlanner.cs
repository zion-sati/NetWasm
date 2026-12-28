// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A dispatch function written again takes the place of the one before for every call of its declaration, so it serves each
// receiver whose override has a function: those the one before served, and those of these calls.
internal sealed class WrittenDispatchPlanner(
    IProgramItemHasher hasher,
    ISharedVirtualDispatchPolicyFactory policies) : IWrittenDispatchPlanner
{
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
    private readonly ISharedVirtualDispatchPolicyFactory _policies = policies ?? throw new ArgumentNullException(nameof(policies));

    public ImmutableArray<SharedVirtualDispatchPlan> Plan(EditedMethods analyzed, ImmutableArray<AnsweredDeclaration> concerned, IReadOnlySet<InputFingerprint> items, WrittenFunctions functions,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(metadata);
        var policy = _policies.Create(metadata.Intrinsics);
        var called = analyzed.Methods.Where(method => !method.Items.All(items.Contains)).SelectMany(static method => method.Instructions.Dispatches)
                .Where(dispatch => dispatch.Declaration.Operation == CilOperation.CallVirtual &&
                    !items.Contains(_hasher.Hash(ProgramItemKinds.Dispatches, ProgramItemNames.Of(dispatch.Declaration))) &&
                    policy.Shares(analyzed.Sites.DispatchCallSites[dispatch.Key]))
                .Select(static dispatch => dispatch.Declaration.Declaration)
                .Select(declaration => new AnsweredDeclaration(declaration, analyzed.Sites.DeclarationTargets[declaration.CanonicalName]));
        return
        [
            .. concerned.Concat(called).DistinctBy(static answered => answered.Declaration.CanonicalName)
                .OrderBy(static answered => answered.Declaration.CanonicalName, StringComparer.Ordinal)
                .Select(answered => new SharedVirtualDispatchPlan(answered.Declaration, [.. answered.Targets.Where(target => functions.Has(target.Method))])),
        ];
    }
}
