// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads what calls and type tests may meet as the program runs.</summary>
internal sealed class KeptCallsReader : IKeptProgramPartReader
{
    public ReachableProgram Read(ReachableProgram program, KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(reader);
        var matching = new Dictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>>();
        return program with
        {
            DispatchCallSites = reader.Entries(() => ReadSite(reader), static site => site.Key),
            TypeTestSites = reader.Values(() =>
            {
                var (caller, offset, target) = (reader.String(), reader.Int(), reader.Type());
                if (!reader.Bool()) matching[target] = reader.Many(reader.Type);
                return new TypeTestSiteModel(caller, offset, target, matching[target]);
            }, static site => site.Key),
            DelegateBindings = reader.Many(() => new ManagedDelegateBinding(
                new ManagedMethodIdentity(reader.String()), new ManagedMethodIdentity(reader.String()), reader.Method(), reader.Method(),
                reader.Many(() => ReadValue(reader)), ReadValue(reader))
            { ClosedOverFirstArgument = reader.Bool() }),
            CallableMethods = reader.Values(reader.Method, static method => method.CanonicalName),
            GeneratedCallees = [.. reader.Many(reader.String)],
            SharedObjectDispatch = reader.Pairs(reader.String, reader.Method),
            ManagedByRefEffects = new(reader.Pairs(reader.String, () => new ManagedByRefMethodEffects(
                [.. reader.Many(reader.Int)], [.. reader.Many(reader.Int)], [.. reader.Many(reader.Int)])))
            {
                Callees = reader.Pairs(reader.String, () => reader.Many(reader.String)),
            },
        };
    }

    private static DispatchCallSiteModel ReadSite(KeptProgramReader reader) => new(reader.String(), reader.Int(), reader.Method(), reader.Targets())
    {
        SharesObjectDispatch = reader.Bool(),
        PreciseTargets = reader.Bool(),
        BoundedTargets = reader.Bool(),
        SlotUnimplemented = reader.Bool(),
        OpenReceivers = reader.Bool(),
        AuditedReceivers = reader.Bool() ? reader.Many(reader.Type) : default,
        AuditMessage = reader.OptionalString(),
        AuditFailure = reader.Optional(reader.Method),
    };

    private static ManagedDelegateValueBinding ReadValue(KeptProgramReader reader) =>
        new(reader.Type(), reader.Type(), (ManagedDelegateAdaptation)reader.Int());
}
