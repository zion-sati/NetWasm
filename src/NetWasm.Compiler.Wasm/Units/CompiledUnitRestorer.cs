// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

internal interface ICompiledUnitRestorer
{
    // The method's emission from its unit, or null when the unit is missing or stale.
    ManagedBodyEmission? Restore(
        string identity,
        string recordIdentity,
        StructuredMethod method,
        MethodRootMap rootMap,
        InstructionModuleTarget target);
}

/// <summary>
/// Reuses a method's unit when its emission input fingerprints the same, every query it
/// recorded answers the same, and every symbol its body calls exists in this module; the
/// body is then copied out of the segment with its indices rebound and the program's numbers as they are now. The unit is read in
/// place: only the body and the names emission needs become managed values. A segment's
/// queries are checked once per compile, by whichever worker first needs each one. One per
/// worker: checking asks the worker's own providers.
/// </summary>
internal sealed class CompiledUnitRestorer(
    CompiledUnitState state,
    IUnitQueryReplayer replayer,
    IUnitCodeRenumberer renumberer,
    IUnitBodyRewriter rewriter) : ICompiledUnitRestorer
{
    public ManagedBodyEmission? Restore(
        string identity,
        string recordIdentity,
        StructuredMethod method,
        MethodRootMap rootMap,
        InstructionModuleTarget target)
    {
        try
        {
            return RestoreUnit(identity, recordIdentity, method, rootMap, target);
        }
        catch (System.IO.InvalidDataException)
        {
            return Miss(ref state.CorruptUnits);
        }
    }

    private ManagedBodyEmission? RestoreUnit(
        string identity,
        string recordIdentity,
        StructuredMethod method,
        MethodRootMap rootMap,
        InstructionModuleTarget target)
    {
        if (state.Store.Find(identity) is not { } location)
            return Miss(ref state.MissingUnits);
        var segment = state.Store.Segments[location.Segment]!;
        var unit = segment.Record(location.Offset);
        if (state.Inputs.Of(identity, rootMap) is not { } input || input != unit.Input)
            return Miss(ref state.InputChanged);
        var edits = new List<UnitBodyEdit>(unit.RelocationCount);
        for (var index = 0; index < unit.RelocationCount; index++)
        {
            var relocation = unit.Relocation(index);
            if (!TryResolve(relocation.Space, unit.RelocationSymbol(index), out var resolved))
                return Miss(ref state.UnresolvedSymbols);
            edits.Add(UnitBodyEdit.Of(new WasmIndexOperand(relocation.Offset, relocation.Length, relocation.Space, resolved,
                relocation.IsSigned33)));
        }
        UnitQueryArguments? arguments = null;
        var renumbered = false;
        for (var index = 0; index < unit.QueryCount; index++)
        {
            var id = unit.QueryId(index);
            ref var slot = ref segment.Marks.Of(id);
            var status = Volatile.Read(ref slot);
            if (status == UnitQueryMarks.Unknown)
            {
                status = Check(segment, id, identity, method, target, ref arguments);
                Volatile.Write(ref slot, status);
            }
            switch (status)
            {
                case UnitQueryMarks.Valid: continue;
                case UnitQueryMarks.Renumbered: renumbered = true; continue;
                case UnitQueryMarks.Unbuildable: return Miss(ref state.UnbuildableQueries);
                case UnitQueryMarks.Failed: return Miss(ref state.ProviderFailures);
                default: return Miss(ref state.ChangedAnswers);
            }
        }
        if (renumbered)
        {
            var renumbering = renumberer.Renumber(segment, unit);
            if (renumbering.Numbers is not { } numbers)
            {
                state.FailedRenumberings.AddOrUpdate(renumbering.Failure, 1, static (_, count) => count + 1);
                return null;
            }
            Interlocked.Increment(ref state.Renumbered);
            edits.AddRange(numbers.Places.Select(UnitBodyEdit.Of));
            edits.Sort(static (left, right) => left.Offset.CompareTo(right.Offset));
        }
        var body = rewriter.Rewrite(unit.Body, CollectionsMarshal.AsSpan(edits)).Body;
        var parameters = ImmutableArray.CreateBuilder<CliValueKind>(unit.ParameterCount);
        for (var index = 0; index < unit.ParameterCount; index++) parameters.Add(unit.Parameter(index));
        var moreResults = ImmutableArray.CreateBuilder<CliValueKind>(unit.MoreResultCount);
        for (var index = 0; index < unit.MoreResultCount; index++) moreResults.Add(unit.MoreResult(index));
        var blocks = ImmutableDictionary.CreateBuilder<int, int>();
        for (var index = 0; index < unit.BlockCount; index++)
        {
            var (block, count) = unit.Block(index);
            blocks[block] = count;
        }
        var environmentKey = unit.EnvironmentKey.IsEmpty ? "" : unit.EnvironmentKey.ToString();
        var function = new WasmFunctionDefinition(
            unit.FunctionName.ToString(), new WasmFunctionType(parameters.MoveToImmutable(), unit.Result)
            {
                MoreResults = moreResults.MoveToImmutable(),
            }, body)
        {
            IsAggressiveInlining = unit.IsAggressiveInlining,
            IsNoInlining = unit.IsNoInlining,
            Method = method.Header.Method.Key,
            CallSites = unit.CallSites(),
        };
        var record = new ManagedMethodEmissionRecord(recordIdentity, environmentKey,
            new ManagedMethodBodyEmission(body, unit.InstructionCount, 0, null,
                environmentKey, FilterEnvironmentLayout.Empty, blocks.ToImmutable()));
        return new(function, environmentKey, FilterEnvironmentLayout.Empty, record)
        {
            Unit = location,
        };
    }

    // Whether a query's recorded answer holds in this compile. Its argument is rebuilt from
    // the identities this method names, then from the program's.
    private int Check(UnitSegment segment, int id, string identity, StructuredMethod method, InstructionModuleTarget target,
        ref UnitQueryArguments? arguments)
    {
        var query = segment.Query(id);
        var body = state.Inputs.Bodies[identity];
        // What a call names is its own body's, which is as the last compile kept it.
        if (query.Kind == UnitQueryKind.ManagedCallSite && !body.WasRead) return UnitQueryMarks.Valid;
        var key = query.Key.ToString();
        arguments ??= UnitQueryArguments.Of(body);
        var answer = replayer.Replay(query.Kind, key, arguments, target);
        if (answer.Status == UnitQueryStatus.Unbuildable && state.Program is { } program)
            answer = replayer.Replay(query.Kind, key, arguments.Before(program.Value), target);
        switch (answer.Status)
        {
            case UnitQueryStatus.Answered:
                if (segment.Take(id, answer.Answer) is not UnitQueryMarks.Changed and var held)
                    return held;
                state.ChangedKinds.AddOrUpdate(query.Kind, 1, static (_, count) => count + 1);
                return UnitQueryMarks.Changed;
            case UnitQueryStatus.Unbuildable:
                state.UnbuildableKinds.AddOrUpdate(query.Kind, 1, static (_, count) => count + 1);
                if (state.UnbuildableKeys.Count < 8)
                {
                    state.UnbuildableKeys.TryAdd(
                        $"{query.Kind} {key} (asked by {method.Header.MethodInstance?.CanonicalName ?? method.Header.Method.Key.ToString()})", 0);
                }
                return UnitQueryMarks.Unbuildable;
            default:
                return UnitQueryMarks.Failed;
        }
    }

    private static ManagedBodyEmission? Miss(ref int reason)
    {
        Interlocked.Increment(ref reason);
        return null;
    }

    private bool TryResolve(WasmIndexSpace space, ReadOnlySpan<char> symbol, out uint index)
    {
        if (space == WasmIndexSpace.Function)
            return state.TryResolve(symbol, out index);
        // Fixed spaces are named by their index, which must not have moved.
        var separator = symbol.IndexOf(':');
        return uint.TryParse(symbol[(separator + 1)..], NumberStyles.None,
            CultureInfo.InvariantCulture, out index);
    }
}
