// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class ManagedBodyBatchEmitter(
    ManagedBodyWorker[] workers,
    IBodyWindowRunner windows,
    IManagedBodyProvider bodies) : IManagedBodyBatchEmitter
{
    private readonly ManagedBodyWorker[] _workers = workers ?? throw new ArgumentNullException(nameof(workers));
    private readonly IBodyWindowRunner _windows = windows ?? throw new ArgumentNullException(nameof(windows));
    private readonly IManagedBodyProvider _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public void Emit(
        ImmutableArray<ManagedDefinitionEmission> ordered,
        IReadOnlyDictionary<EntityKey, StructuredMethod> methods,
        IReadOnlyDictionary<EntityKey, MethodRootMap> rootMaps,
        InstructionModuleTarget target,
        IFunctionIndexResolver indices,
        Action<int, ManagedBodyEmission> consume,
        Action<int, IReadOnlyList<ManagedBodyEmission>>? prepare = null) =>
        _windows.Run(ordered.Length, (worker, index) =>
        {
            var (identity, key) = ordered[index];
            return _bodies.Provide(worker, index,
                new(identity, key.ToString(), methods[key], rootMaps[key], key, Instance: null), target, indices);
        }, consume, prepare);

    public void Emit(
        ImmutableArray<ManagedMethodIdentity> ordered,
        IReadOnlyDictionary<string, MethodInstanceModel> instances,
        IReadOnlyDictionary<string, StructuredMethod> methods,
        IReadOnlyDictionary<string, MethodRootMap> rootMaps,
        InstructionModuleTarget target,
        IFunctionIndexResolver indices,
        Action<int, ManagedBodyEmission> consume,
        Action<int, IReadOnlyList<ManagedBodyEmission>>? prepare = null) =>
        _windows.Run(ordered.Length, (worker, index) =>
        {
            var identity = ordered[index];
            var key = identity.CanonicalName;
            var instance = instances[key];
            return _bodies.Provide(worker, index,
                new(identity, key, methods[key], rootMaps[key], instance.Definition.Key, instance), target, indices);
        }, consume, prepare);

    public void Dispose()
    {
        foreach (var worker in _workers)
            worker.Dispose();
    }
}
