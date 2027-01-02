// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Emits single methods against a replayed last compile.</summary>
internal interface IReplayMethodEmitter : IDisposable
{
    // The method's function, emitted as the last compile's module would hold it.
    WasmFunctionDefinition Emit(ManagedBodySource source);

    // The function that serves the virtual calls of a declaration.
    WasmFunctionDefinition Emit(SharedVirtualDispatchPlan dispatch);

    // The function that runs a static constructor once.
    WasmFunctionDefinition Emit(StaticInitializerFunction initializer);

    // The function that registers the Type objects edits have added.
    WasmFunctionDefinition Emit(AddedTypeRegistrations added);

    // The functions that call the delegates of types that no code of the program called one of.
    AddedDelegateCode Emit(AddedDelegates added);

    // The functions of filters in methods that this has emitted, and the one that calls them.
    AddedFilterCode Emit(AddedFilters added);
}

internal interface IReplayMethodEmitterFactory
{
    IReplayMethodEmitter Create(UnitReplay replay, ITypeRepository types, ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields, IMethodRepository methods, ISymbolFormatter symbols, ITypeClassifier typeClassifier,
        IRuntimeIntrinsicRegistry intrinsics, WasmTarget target);
}

internal sealed class ReplayMethodEmitterFactory(ISingleBodyEmitter bodies, ILogger<WasmModuleEmitterFactory> logger) : IReplayMethodEmitterFactory
{
    public IReplayMethodEmitter Create(UnitReplay replay, ITypeRepository types, ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields, IMethodRepository methods, ISymbolFormatter symbols, ITypeClassifier typeClassifier,
        IRuntimeIntrinsicRegistry intrinsics, WasmTarget target)
    {
        ArgumentNullException.ThrowIfNull(replay);
        var capabilities = replay.Capabilities(types, typeDefinitions, fields, methods, symbols, typeClassifier, intrinsics,
            new UnitTargetLayout(WasmTargetLayout.For(target)), logger, structuring: null);
        return new ReplayMethodEmitter(replay, ManagedBodyWorkerCompositionRoot.Create(capabilities, replay.Fork), bodies);
    }
}

internal sealed class ReplayMethodEmitter(UnitReplay replay, ManagedBodyWorker worker, ISingleBodyEmitter bodies) : IReplayMethodEmitter
{
    // The worker's log keeps each method's events under a number of its own.
    private int _emitted;

    private readonly List<ManagedBodyEmission> _bodies = [];

    public WasmFunctionDefinition Emit(ManagedBodySource source)
    {
        worker.Logger.BeginMethod(_emitted++);
        try
        {
            var emission = bodies.Emit(worker, source, replay.Target, replay.Indices);
            _bodies.Add(emission with { Environment = emission.Environment with { ParentRootMap = emission.Environment.ParentRootMap ?? source.Roots } });
            return emission.Function;
        }
        finally
        {
            worker.Logger.EndMethod();
        }
    }

    public WasmFunctionDefinition Emit(SharedVirtualDispatchPlan dispatch)
    {
        var functions = new List<WasmFunctionDefinition>(1);
        worker.SharedDispatches.Append(functions, [dispatch], replay.Target.StaticInitializerGuards, replay.Indices);
        return functions[0];
    }

    public WasmFunctionDefinition Emit(StaticInitializerFunction initializer) => new(initializer.Name, WasmFunctionType.Create(CliValueKind.Void),
        worker.StaticInitializers.Emit(initializer, replay.Target.ModuleData.StaticInitializerFunctions!));

    public WasmFunctionDefinition Emit(AddedTypeRegistrations added) => new(RuntimeInitializerFunctionAppender.AddedTypeObjects,
        WasmFunctionType.Create(CliValueKind.Void), worker.AddedTypeObjects.Emit(added, replay.Target.RuntimeImportSelection));

    public AddedDelegateCode Emit(AddedDelegates added) => worker.AddedDelegates.Emit(added, replay.Target.StaticInitializerGuards, replay.Indices);

    public AddedFilterCode Emit(AddedFilters added) => worker.AddedFilters.Emit(added, _bodies, replay.Target, replay.Indices);

    public void Dispose() => worker.Dispose();
}
