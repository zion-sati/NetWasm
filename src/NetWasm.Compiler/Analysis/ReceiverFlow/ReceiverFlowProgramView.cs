// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// What the receiver flow engine reads of a program: its bodies, its dispatched calls with the targets known so far,
// and the methods code no body shows calls (boundaries) or the runtime enters (entries). A finished program answers
// once; the closure's ledger answers again at each settle, with more, and gives each body's roots once
// (ReceiverFlowBodyRoots): the engine takes each method once anyway.
internal interface IReceiverFlowProgramView
{
    // Each method's body, by canonical name.
    IEntryLookup<string, ManagedMethodBody> MethodBodies { get; }

    IEnumerable<ManagedMethodBody> Bodies { get; }

    // The dispatched calls, by site key.
    IMembership<string> DispatchSites { get; }

    // A dispatched call's targets, with an identity that calls sharing one list share.
    IEntryLookup<string, DispatchTargetList> DispatchTargets { get; }

    // A list's targets now, by the identity DispatchTargets gave it; no entry for a list that does not grow.
    IEntryLookup<object, IReadOnlyCollection<DispatchTargetModel>> CurrentTargets { get; }

    IEnumerable<MethodInstanceModel> Boundaries { get; }

    IEnumerable<MethodInstanceModel> Entries { get; }

    // Methods whose address the program takes: those not seen made into a delegate the engine follows are boundaries.
    IEnumerable<MethodInstanceModel> Callables { get; }

    // The structures Marshal's structure members convert, nested ones included: PtrToStructure writes their reference
    // fields through memory no body shows.
    IEnumerable<CliTypeIdentity> MarshalledStructures { get; }

    // The comparisons with typeof whose guarded code the flow holds until their groups open.
    ReceiverFlowGuards Guards { get; }
}

// The comparisons with typeof in a closure's bodies, as the receiver flow reads them (TypeSwitches.TypeSwitchLedger): the
// group of each instruction they guard, whether each group has opened, and the groups opened so far, in order. A finished
// program has none: its bodies hold no code of a group that did not open.
internal sealed class ReceiverFlowGuards
{
    private readonly TypeSwitches.TypeSwitchLedger? _switches;

    internal ReceiverFlowGuards(TypeSwitches.TypeSwitchLedger? switches) => _switches = switches;

    public static ReceiverFlowGuards None { get; } = new(null);

    // The group of each instruction a comparison in the method guards, by offset; null for a method without one.
    internal IReadOnlyDictionary<int, int>? Offsets(string method) =>
        _switches is not null && _switches.Methods.TryGetValue(method, out var found) ? found.Analysis.TypeSwitchOffsets : null;

    // Only guarded code asks, and a finished program's view (None) gives no method a group (Offsets).
    internal bool IsOpen(string method, int group) => _switches!.Methods[method].Open[group];

    internal IReadOnlyList<(string Method, int Group)> Opened => _switches?.Opened ?? [];
}

// A dispatched call's target list: the identity calls sharing the list share, and its targets.
internal readonly record struct DispatchTargetList(object List, IReadOnlyCollection<DispatchTargetModel> Targets);

// A finished program, after the closure.
internal sealed class ReachableProgramFlowView : IReceiverFlowProgramView
{
    private readonly ReachableProgram _program;
    private readonly ReachabilityRoots _roots;
    private readonly Dictionary<string, ManagedMethodBody> _bodies = new(StringComparer.Ordinal);

    public ReachableProgramFlowView(ReachableProgram program, ReachabilityRoots roots)
    {
        _program = program ?? throw new ArgumentNullException(nameof(program));
        _roots = roots ?? throw new ArgumentNullException(nameof(roots));
        foreach (var body in program.Methods.Values.Concat(program.ConstructedMethods.Values))
            _bodies.TryAdd(body.Method.CanonicalName, body);
        MethodBodies = Lookups.Of(_bodies);
        DispatchSites = new Sites(program);
        DispatchTargets = new Targets(program);
    }

    public IEntryLookup<string, ManagedMethodBody> MethodBodies { get; }

    public IEnumerable<ManagedMethodBody> Bodies => _bodies.Values;

    public IMembership<string> DispatchSites { get; }

    public IEntryLookup<string, DispatchTargetList> DispatchTargets { get; }

    // A finished program's lists do not grow.
    public IEntryLookup<object, IReadOnlyCollection<DispatchTargetModel>> CurrentTargets { get; } =
        Lookups.NoEntries<object, IReadOnlyCollection<DispatchTargetModel>>();

    public IEnumerable<MethodInstanceModel> Boundaries
    {
        get
        {
            var keys = _roots.Methods.Concat(_roots.InvokedMethods).Concat(_program.Exports.Select(static export => export.Method));
            if (_program.EntryPoint is { } entry) keys = keys.Append(entry.Key);
            foreach (var key in keys)
            {
                if (_program.Methods.TryGetValue(key, out var body)) yield return body.Method;
            }
            foreach (var method in _program.NativeCallbacks.Values.Concat(_program.MethodDescriptors.Values)
                .Concat(_program.Finalizers.Values).Concat(_program.SharedObjectDispatch.Values)
                .Concat(_program.JavaScriptConversions.Values).Concat(_program.StructMarshallingConstructors.Values))
            {
                yield return method;
            }
            foreach (var method in ReceiverFlowBoundaries.Generated(_bodies, _program.Methods, _program.GeneratedCallees))
                yield return method;
        }
    }

    public IEnumerable<MethodInstanceModel> Entries => ReceiverFlowBoundaries.Entries(_bodies, _program.Methods,
        _program.StaticInitializers.Concat(_program.ModuleInitializers), _program.ConstructedStaticInitializers);

    public IEnumerable<MethodInstanceModel> Callables => _program.CallableMethods.Values;

    public IEnumerable<CliTypeIdentity> MarshalledStructures => _program.StructMarshallingTypes;

    public ReceiverFlowGuards Guards => ReceiverFlowGuards.None;


    private sealed class Sites(ReachableProgram program) : IMembership<string>
    {
        public bool Contains(string key) => program.DispatchCallSites.ContainsKey(key);
    }

    // Each call's target array is its list: calls the program builder gave one list share it.
    private sealed class Targets(ReachableProgram program) : IEntryLookup<string, DispatchTargetList>
    {
        public bool TryGetValue(string key, out DispatchTargetList value)
        {
            // A site's targets are never a default array (the program builder and the unit codec make each).
            if (program.DispatchCallSites.TryGetValue(key, out var site))
            {
                var array = System.Runtime.InteropServices.ImmutableCollectionsMarshal.AsArray(site.Targets)!;
                value = new(array, array);
                return true;
            }
            value = default;
            return false;
        }
    }
}

// The boundaries and entries both views share: what generated code and the runtime call.
internal static class ReceiverFlowBoundaries
{
    // A runtime-async method's resumption stub and lowered body, and the methods the closure recorded as called by
    // generated code.
    public static IEnumerable<MethodInstanceModel> Generated(IReadOnlyDictionary<string, ManagedMethodBody> bodies,
        IReadOnlyDictionary<EntityKey, ManagedMethodBody> definitions, IEnumerable<string> generatedCallees)
    {
        foreach (var body in bodies.Values)
        {
            foreach (var method in GeneratedBy(body, definitions)) yield return method;
        }
        foreach (var method in Callees(bodies, generatedCallees)) yield return method;
    }

    // The generated code a body stands for: the body itself where it is a runtime-async method's lowered body or an
    // async iterator's Dispose, and the method's resumption stub and lowered body, those the definitions hold.
    public static IEnumerable<MethodInstanceModel> GeneratedBy(ManagedMethodBody body,
        IReadOnlyDictionary<EntityKey, ManagedMethodBody> definitions)
    {
        var definition = body.Method.Definition;
        if (definition.RuntimeAsyncBodyOf is not null || definition.AsyncIteratorDisposeOf is not null) yield return body.Method;
        if (definition.RuntimeAsyncResumer is { } resumer && definitions.TryGetValue(resumer, out var stub)) yield return stub.Method;
        if (definition.RuntimeAsyncBody is { } lowered && definitions.TryGetValue(lowered, out var inner)) yield return inner.Method;
    }

    // Whether a body names a resumption stub or lowered body the definitions do not hold yet (GeneratedBy leaves it out).
    public static bool AwaitsDefinitions(ManagedMethodBody body, IReadOnlyDictionary<EntityKey, ManagedMethodBody> definitions) =>
        (body.Method.Definition.RuntimeAsyncResumer is { } resumer && !definitions.ContainsKey(resumer)) ||
        (body.Method.Definition.RuntimeAsyncBody is { } lowered && !definitions.ContainsKey(lowered));

    // The methods the closure recorded as called by generated code.
    public static IEnumerable<MethodInstanceModel> Callees(IReadOnlyDictionary<string, ManagedMethodBody> bodies,
        IEnumerable<string> generatedCallees)
    {
        foreach (var name in generatedCallees)
        {
            if (bodies.TryGetValue(name, out var body)) yield return body.Method;
        }
    }

    // Static and module initializers, and every static constructor: the runtime runs them, with no arguments.
    public static IEnumerable<MethodInstanceModel> Entries(IReadOnlyDictionary<string, ManagedMethodBody> bodies,
        IReadOnlyDictionary<EntityKey, ManagedMethodBody> definitions, IEnumerable<EntityKey> initializers,
        IEnumerable<string> constructedInitializers)
    {
        foreach (var method in Initializers(bodies, definitions, initializers, constructedInitializers)) yield return method;
        foreach (var body in bodies.Values)
        {
            if (IsStaticConstructor(body)) yield return body.Method;
        }
    }

    // Static and module initializers.
    public static IEnumerable<MethodInstanceModel> Initializers(IReadOnlyDictionary<string, ManagedMethodBody> bodies,
        IReadOnlyDictionary<EntityKey, ManagedMethodBody> definitions, IEnumerable<EntityKey> initializers,
        IEnumerable<string> constructedInitializers)
    {
        foreach (var key in initializers)
        {
            if (definitions.TryGetValue(key, out var body)) yield return body.Method;
        }
        foreach (var name in constructedInitializers)
        {
            if (bodies.TryGetValue(name, out var body)) yield return body.Method;
        }
    }

    public static bool IsStaticConstructor(ManagedMethodBody body) => body.Method.Definition is { Name: ".cctor", IsStatic: true };
}
