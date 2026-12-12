// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Delegates;

namespace NetWasm.Compiler.Analysis.Reachability;

internal sealed class ReachableMethodApplier(
    IReachabilityInstructionApplier instructions,
    IJavaScriptErrorConstructorRecorder exportFailures,
    ILazyPieceStopRecorder lazyPieceStops) : IReachableMethodApplier
{
    private readonly ILazyPieceStopRecorder _lazyPieceStops = lazyPieceStops ??
        throw new ArgumentNullException(nameof(lazyPieceStops));

    private readonly IJavaScriptErrorConstructorRecorder _exportFailures = exportFailures ??
        throw new ArgumentNullException(nameof(exportFailures));

    private readonly IReachabilityInstructionApplier _instructions = instructions ??
        throw new ArgumentNullException(nameof(instructions));

    public void Apply(ReachabilitySession session, ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(analysis);
        foreach (var requirement in analysis.Exceptions)
        {
            session.AddImplicit(requirement.Kind, requirement.TypeName);
        }
        foreach (var catchType in analysis.CatchTypes)
        {
            session.State.Types.Add(catchType);
        }
        ApplyCatchTypes(session, analysis.ReachableRegions);
        session.State.Contributions[analysis.Method.CanonicalName] = new(analysis.Method.Definition.Key, analysis.Contribution);
        if (analysis.Method.IsConstructed)
        {
            session.State.ConstructedMethods.Add(analysis.Method.CanonicalName, analysis.Body);
        }
        else
        {
            session.State.Methods.Add(analysis.Method.Definition.Key, analysis.Body);
        }
        _instructions.Apply(session, analysis.Instructions);
        _exportFailures.Record(session, analysis.Method);
        _lazyPieceStops.Record(session, analysis.Method);
        session.State.RequiredTypes.UnionWith(analysis.RequiredTypes);
        if (analysis.OptimizedAgain) session.State.OptimizedAgain.Add(analysis.Method.CanonicalName);
        if (!analysis.Body.Body.InlinedMethods.IsEmpty)
            session.State.InlinedMethods[analysis.Method.CanonicalName] = analysis.Body.Body.InlinedMethods;
        // A scan of the type table can make any type's Type object; the comparisons with typeof the body makes wait for
        // their types (TypeSwitches.TypeSwitchLedger).
        if (ReachabilityMarkers.ScansTypeTable(analysis.Method)) session.State.TypeSwitches.Scan();
        session.State.TypeSwitches.File(analysis);
    }

    // The catch types of the handlers that can run: each catch's exception can be made and caught.
    internal static void ApplyCatchTypes(ReachabilitySession session, ImmutableArray<CilExceptionRegion> regions)
    {
        foreach (var region in regions)
        {
            if (region.CatchTypeIdentity is not { } identity)
                continue;
            if (identity.ContainsGenericParameters)
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.UnsupportedMetadata, "An executable catch type must be closed."));
            session.AddRuntimeType(identity);
            session.AddConstructedType(identity);
        }
    }
}
