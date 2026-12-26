// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// One root-map worker's side of the compile's units. Its providers record the
/// whole-program facts a method's root-map analysis reads (value layouts, dispatch sites,
/// which callees may allocate), kept for the method's unit. A method whose unit kept its
/// root map takes that map instead of analyzing, when the unit's input matches and every
/// fact it recorded still holds; under verification it is analyzed too and must match.
/// </summary>
internal sealed class UnitRootMapRecorder
{
    private readonly CompiledUnitState _state;
    private readonly IUnitTypeResolver _types;
    private readonly UnitDependencyLog _log = new();

    public UnitRootMapRecorder(
        CompiledUnitState state,
        IValueLayoutProvider values,
        IEntryLookup<string, DispatchCallSiteModel> dispatchCallSites,
        IMembership<EntityKey> allocatingMethods,
        IMembership<string> allocatingConstructedMethods,
        IUnitTypeResolver types)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _types = types ?? throw new ArgumentNullException(nameof(types));
        Values = new RecordingValueLayoutProvider(values, _log);
        DispatchCallSites = new RecordingLookup<string, DispatchCallSiteModel>(
            dispatchCallSites, _log, UnitQueryKind.DispatchCallSite,
            static key => key, static (ref answer, site) => answer.Add(site));
        AllocatingMethods = new RecordingMembership<EntityKey>(
            allocatingMethods, _log, UnitQueryKind.AllocatingMethod, UnitQueryKeys.Of);
        AllocatingConstructedMethods = new RecordingMembership<string>(
            allocatingConstructedMethods, _log, UnitQueryKind.AllocatingConstructedMethod, static key => key);
    }

    public IValueLayoutProvider Values { get; }
    public IEntryLookup<string, DispatchCallSiteModel> DispatchCallSites { get; }
    public IMembership<EntityKey> AllocatingMethods { get; }
    public IMembership<string> AllocatingConstructedMethods { get; }

    // The method's root map: its unit's where that holds, otherwise analyzed with the facts
    // it reads recorded for its unit.
    internal MethodRootMap Map(ManagedMethodBody method, Func<MethodRootMap> analyze)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(analyze);
        var identity = method.Method.CanonicalName;
        var restored = Restore(method, identity);
        if (restored is not null && !_state.Verifies)
            return restored;
        _log.Begin();
        MethodRootMap analyzed;
        try
        {
            analyzed = analyze();
        }
        finally
        {
            _state.RootMapDependencies[identity] = _log.End();
        }
        if (restored is null)
            return analyzed;
        var expected = new UnitFingerprintBuilder();
        expected.Add(analyzed);
        var actual = new UnitFingerprintBuilder();
        actual.Add(restored);
        return expected.Finish() == actual.Finish()
            ? restored
            : throw new InvalidOperationException(
                $"The compiled unit of {identity} restored a root map that differs from analysis.");
    }

    private MethodRootMap? Restore(ManagedMethodBody method, string identity)
    {
        var store = _state.Store;
        // A store another process replaced or damaged costs reuse, never the compile.
        try
        {
            if (store.Find(identity) is not { } location)
                return null;
            var segment = store.Segments[location.Segment]!;
            var unit = segment.Record(location.Offset);
            if (!unit.HasRootMap)
                return null;
            UnitQueryArguments? arguments = null;
            CliTypeIdentity? Type(string name)
            {
                arguments ??= Arguments(method);
                return _types.Resolve(name, arguments);
            }
            var map = UnitRootMapReader.Read(unit.RootMapBytes, method.Method.Definition.Key, Type);
            if (map is null || _state.Inputs.Of(identity, map) is not { } input || input != unit.Input)
                return null;
            for (var index = 0; index < unit.RootMapQueryCount; index++)
            {
                var id = unit.RootMapQueryId(index);
                ref var slot = ref segment.Marks.Of(id);
                var status = Volatile.Read(ref slot);
                if (status == UnitQueryMarks.Unknown)
                {
                    status = Check(segment, id, method, ref arguments);
                    Volatile.Write(ref slot, status);
                }
                if (status is not (UnitQueryMarks.Valid or UnitQueryMarks.Renumbered))
                    return null;
            }
            _state.RootMapSources[identity] = location;
            Interlocked.Increment(ref _state.RestoredRootMaps);
            return map;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    // What the method names; a body the last compile kept tells little of it, so then what the program names.
    private UnitQueryArguments Arguments(ManagedMethodBody method)
    {
        var own = UnitQueryArguments.Of(method);
        return method.WasRead || _state.Program is not { } program ? own : own.Before(program.Value);
    }

    // Whether a recorded fact holds in this compile, asked through the recording providers
    // that recorded it.
    private int Check(UnitSegment segment, int id, ManagedMethodBody method, ref UnitQueryArguments? arguments)
    {
        var query = segment.Query(id);
        var key = query.Key.ToString();
        bool asked;
        _log.Begin();
        try
        {
            asked = Ask(query.Kind, key, method, ref arguments);
        }
        catch (CompilerException)
        {
            _log.End();
            return UnitQueryMarks.Failed;
        }
        catch (KeyNotFoundException)
        {
            _log.End();
            return UnitQueryMarks.Failed;
        }
        var answers = _log.End();
        if (!asked)
            return UnitQueryMarks.Unbuildable;
        foreach (var answer in answers)
        {
            if (answer.Kind == query.Kind && string.Equals(answer.Key, key, StringComparison.Ordinal))
                return segment.Take(id, answer.Answer);
        }
        return UnitQueryMarks.Unbuildable;
    }

    private bool Ask(UnitQueryKind kind, string key, ManagedMethodBody method, ref UnitQueryArguments? arguments)
    {
        switch (kind)
        {
            case UnitQueryKind.ValueLayout:
                arguments ??= Arguments(method);
                if (_types.Resolve(key, arguments) is not { } type) return false;
                _ = Values.GetValueLayout(type);
                return true;
            case UnitQueryKind.DispatchCallSite:
                _ = DispatchCallSites.TryGetValue(key, out _);
                return true;
            case UnitQueryKind.AllocatingMethod:
                if (!UnitQueryReplayer.TryParse(key, out var definition)) return false;
                _ = AllocatingMethods.Contains(definition);
                return true;
            case UnitQueryKind.AllocatingConstructedMethod:
                _ = AllocatingConstructedMethods.Contains(key);
                return true;
            default:
                return false;
        }
    }
}
