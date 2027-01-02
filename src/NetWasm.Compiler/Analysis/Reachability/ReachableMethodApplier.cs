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
    ILazyPieceStopRecorder lazyPieceStops,
    IReachableCatchTypeApplier catchTypes,
    IReplacedExceptionRecorder replacedExceptions) : IReachableMethodApplier
{
    private readonly IReachableCatchTypeApplier _catchTypes = catchTypes ??
        throw new ArgumentNullException(nameof(catchTypes));

    private readonly IReplacedExceptionRecorder _replacedExceptions = replacedExceptions ??
        throw new ArgumentNullException(nameof(replacedExceptions));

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
        _catchTypes.Apply(session, analysis.ReachableRegions);
        session.State.Contributions[analysis.Method.CanonicalName] = new(analysis.Method.Definition.Key, analysis.Contribution);
        session.State.Items.UnionWith(analysis.Items);
        session.State.AddBody(analysis.Method, analysis.Body);
        _instructions.Apply(session, analysis.Instructions);
        _exportFailures.Record(session, analysis.Method);
        _lazyPieceStops.Record(session, analysis.Method);
        _replacedExceptions.Record(session, analysis);
        session.AddRequiredTypes(analysis.RequiredTypes);
        if (analysis.OptimizedAgain) session.State.OptimizedAgain.Add(analysis.Method.CanonicalName);
        if (!analysis.Body.Body.InlinedMethods.IsEmpty)
            session.State.InlinedMethods[analysis.Method.CanonicalName] = analysis.Body.Body.InlinedMethods;
        // A scan of the type table can make any type's Type object, except a lookup of an instantiation that every body which
        // calls it gave the definition for (LookedUpDefinitions); one reached without such a call counts as any scan. The
        // comparisons with typeof the body makes wait for their types (TypeSwitches.TypeSwitchLedger).
        if (ReachabilityMarkers.ScansTypeTable(analysis.Method) &&
            !(ReachabilityMarkers.FindsConstructedType(analysis.Method) && session.State.TypeSwitches.LooksUp))
        {
            session.State.TypeSwitches.Scan();
        }
        session.State.TypeSwitches.File(analysis);
    }
}
