// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// Fingerprints each method's emission input: its analyzed body, the structuring policy, its
/// root map and the shapes of the assemblies its body names.
/// </summary>
internal sealed class CompiledUnitInputs(
    FrozenDictionary<string, ManagedMethodBody> bodies,
    string policy,
    FrozenDictionary<string, UnitFingerprint> assemblyShapes,
    IKeptUnitInputReader kept)
{
    private readonly ConcurrentDictionary<string, (MethodRootMap RootMap, UnitFingerprint? Input)> _inputs =
        new(StringComparer.Ordinal);

    internal static CompiledUnitInputs None => new(FrozenDictionary<string, ManagedMethodBody>.Empty, "",
        FrozenDictionary<string, UnitFingerprint>.Empty, new KeptUnitInputReader(UnitStore.Empty));

    private readonly IKeptUnitInputReader _kept = kept ?? throw new ArgumentNullException(nameof(kept));

    // The analyzed bodies by method identity.
    internal FrozenDictionary<string, ManagedMethodBody> Bodies { get; } =
        bodies ?? throw new ArgumentNullException(nameof(bodies));

    // The target and how methods are structured; part of every unit's input.
    private readonly string _policy = policy ?? throw new ArgumentNullException(nameof(policy));

    // By assembly name, a fingerprint of the shapes of the assembly and every assembly it
    // references, directly or not: a unit depends on those of each assembly its method names.
    private readonly FrozenDictionary<string, UnitFingerprint> _assemblyShapes =
        assemblyShapes ?? throw new ArgumentNullException(nameof(assemblyShapes));

    // A method's emission input: its analyzed body, the structuring policy and its root map.
    // Fingerprinted once per root map: restoring the root map, outlining and restoring the
    // method all ask.
    internal UnitFingerprint? Of(string identity, MethodRootMap rootMap)
    {
        // A body the last compile kept is what its unit was compiled from, until something reads it.
        if (Bodies.TryGetValue(identity, out var body) && !body.WasRead) return _kept.Read(identity);
        if (_inputs.TryGetValue(identity, out var known) && ReferenceEquals(known.RootMap, rootMap))
            return known.Input;
        var input = Fingerprint(identity, rootMap);
        _inputs[identity] = (rootMap, input);
        return input;
    }

    private UnitFingerprint? Fingerprint(string identity, MethodRootMap rootMap)
    {
        if (!Bodies.TryGetValue(identity, out var body)) return null;
        var input = new UnitFingerprintBuilder();
        input.Add(body);
        input.Add(_policy);
        input.Add(rootMap);
        var assemblies = new HashSet<string>(StringComparer.Ordinal);
        UnitAssemblies.Collect(body, assemblies);
        input.Add(assemblies.Count);
        foreach (var name in assemblies.Order(StringComparer.Ordinal))
        {
            input.Add(name);
            var shape = _assemblyShapes.GetValueOrDefault(name);
            input.Add((long)shape.First);
            input.Add((long)shape.Second);
        }
        return input.Finish();
    }
}
