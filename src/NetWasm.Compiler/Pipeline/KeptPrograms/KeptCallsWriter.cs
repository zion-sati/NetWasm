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

/// <summary>Writes what calls and type tests may meet as the program runs.</summary>
internal sealed class KeptCallsWriter : IKeptProgramPartWriter
{
    public void Write(ReachableProgram program, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Values(program.DispatchCallSites, site => Write(site, writer));
        // A program tests for a type at many places, which match the same types.
        var matching = new Dictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>>();
        writer.Values(program.TypeTestSites, site =>
        {
            writer.String(site.Caller);
            writer.Int(site.IlOffset);
            writer.Type(site.TargetType);
            var shares = matching.TryGetValue(site.TargetType, out var types) && types.AsSpan().SequenceEqual(site.MatchingTypes.AsSpan());
            writer.Bool(shares);
            if (shares) return;
            writer.Many(site.MatchingTypes, writer.Type);
            matching[site.TargetType] = site.MatchingTypes;
        });
        writer.Many(program.DelegateBindings, binding =>
        {
            writer.String(binding.InvokeIdentity.CanonicalName);
            writer.String(binding.TargetIdentity.CanonicalName);
            writer.Method(binding.Invoke);
            writer.Method(binding.Target);
            writer.Many(binding.ParameterBindings, value => Write(value, writer));
            Write(binding.ReturnBinding, writer);
            writer.Bool(binding.ClosedOverFirstArgument);
        });
        writer.Values(program.CallableMethods, writer.Method);
        writer.Many(program.GeneratedCallees, writer.String);
        writer.Pairs(program.SharedObjectDispatch, writer.String, writer.Method);
        writer.Pairs(program.ManagedByRefEffects.Methods, writer.String, effects =>
        {
            writer.Many(effects.WrittenArguments, writer.Int);
            writer.Many(effects.EscapedArguments, writer.Int);
            writer.Many(effects.ReturnedArgumentAliases, writer.Int);
        });
        writer.Pairs(program.ManagedByRefEffects.Callees, writer.String, callees => writer.Many(callees, writer.String));
    }

    private static void Write(DispatchCallSiteModel site, KeptProgramWriter writer)
    {
        writer.String(site.Caller);
        writer.Int(site.IlOffset);
        writer.Method(site.Declaration);
        writer.Targets(site.Targets);
        writer.Bool(site.SharesObjectDispatch);
        writer.Bool(site.PreciseTargets);
        writer.Bool(site.BoundedTargets);
        writer.Bool(site.SlotUnimplemented);
        writer.Bool(site.OpenReceivers);
        writer.Bool(!site.AuditedReceivers.IsDefault);
        if (!site.AuditedReceivers.IsDefault) writer.Many(site.AuditedReceivers, writer.Type);
        writer.String(site.AuditMessage);
        writer.Optional(site.AuditFailure, writer.Method);
    }

    private static void Write(ManagedDelegateValueBinding value, KeptProgramWriter writer)
    {
        writer.Type(value.SourceType);
        writer.Type(value.TargetType);
        writer.Int((int)value.Adaptation);
    }
}
