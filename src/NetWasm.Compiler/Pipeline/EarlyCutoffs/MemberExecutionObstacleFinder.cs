// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A compiled expression tree runs a virtual member through a list of the types that answer it, which only a whole compile writes.
/// </summary>
internal sealed class MemberExecutionObstacleFinder : IMemberExecutionObstacleFinder
{
    public string? Find(UnitPlans plans, ImmutableArray<CliTypeIdentity> receivers, ChangedOverrides overrides, IAnsweredDeclarationFinder answered, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(overrides);
        ArgumentNullException.ThrowIfNull(answered);
        ArgumentNullException.ThrowIfNull(metadata);
        var members = plans.Target.MethodPlans.MemberExecution.Plan.Read().Methods.Values.Where(static member => member.RequiresDispatch).ToArray();
        if (members.Length == 0) return null;
        // An enum with other members counts as a receiver and as an override. The list has it, and names a method that is written again.
        var listed = members.SelectMany(static member => member.Targets.Select(target => (member.Callee.CanonicalName, target.ReceiverType.CanonicalName))).ToHashSet();
        var changed = members.Select(static member => member.Callee).Where(member => overrides.Names.Contains(member.Definition.Name)).ToArray();
        return answered.Find([.. members.Select(static member => member.Callee)], receivers).SelectMany(Named).Where(answer => !listed.Contains((answer.Member, answer.Receiver)))
            .Concat(answered.Find(changed, [.. overrides.Receivers.Where(type => !metadata.TypeDefinitions.ResolveTypeIdentity(type).IsEnum)]).SelectMany(Named))
            .Select(static answer => $"an expression tree can call {answer.Member}, which the edit gives {answer.Receiver} an answer for").FirstOrDefault();
    }

    private static IEnumerable<(string Member, string Receiver)> Named(AnsweredDeclaration answered) =>
        answered.Targets.Select(target => (answered.Declaration.CanonicalName, target.ReceiverType.CanonicalName));
}
