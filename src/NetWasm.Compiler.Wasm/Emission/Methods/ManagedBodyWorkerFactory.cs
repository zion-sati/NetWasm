// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.PatchedPrograms;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class ManagedBodySharedCapabilities(
    ITypeRepository types,
    ITypeDefinitionResolver typeDefinitions,
    IFieldRepository fields,
    IMethodRepository methods,
    ISymbolFormatter symbols,
    ITypeClassifier typeClassifier,
    IRuntimeIntrinsicRegistry intrinsics,
    ITargetLayout targetLayout,
    ITypeLayoutProvider typeLayouts,
    IStaticFieldLayoutProvider staticFields,
    IStaticDataLayout staticData,
    IMemberDescriptorLayout memberDescriptors,
    IRuntimeObjectLayout runtimeObjects,
    IManagedExceptionObjectProvider exceptionObjects,
    ITypeDescriptorSource typeDescriptors,
    ILogger<WasmModuleEmitterFactory> logger,
    CompiledUnitState? units = null)
{
    public ITypeRepository Types { get; } = types;
    public ITypeDefinitionResolver TypeDefinitions { get; } = typeDefinitions;
    public IFieldRepository Fields { get; } = fields;
    public IMethodRepository Methods { get; } = methods;
    public ISymbolFormatter Symbols { get; } = symbols;
    public ITypeClassifier TypeClassifier { get; } = typeClassifier;
    public IRuntimeIntrinsicRegistry Intrinsics { get; } = intrinsics;
    public ITargetLayout TargetLayout { get; } = targetLayout;
    public ITypeLayoutProvider TypeLayouts { get; } = typeLayouts;
    public IStaticFieldLayoutProvider StaticFields { get; } = staticFields;
    public IStaticDataLayout StaticData { get; } = staticData;
    public IMemberDescriptorLayout MemberDescriptors { get; } = memberDescriptors;
    public IRuntimeObjectLayout RuntimeObjects { get; } = runtimeObjects;
    public IManagedExceptionObjectProvider ExceptionObjects { get; } = exceptionObjects;
    public ITypeDescriptorSource TypeDescriptors { get; } = typeDescriptors;
    public ILogger<WasmModuleEmitterFactory> Logger { get; } = logger;
    // The compile's compiled units; each worker restores and records against them.
    public CompiledUnitState? Units { get; } = units?.Directory is null ? null : units;
    // Structures outlined methods when they are emitted after all.
    public IWasmMethodLowerer? Structuring { get; init; } = units?.Structuring;
    // What a replay answers a struct's compared fields with; null where they are planned from the program's metadata.
    public IValueTypeEqualityFieldPlanner? ComparedFields { get; init; }
    // WasmEmissionRequest.Barebones.
    public bool Barebones { get; init; }

    // WasmEmissionRequest.BarebonesExceptions.
    public bool BarebonesExceptions { get; init; }

    // Whether edits patch the program as it runs (WasmEmissionRequest.PatchReserve).
    public bool TakesEdits { get; init; }
}

internal interface IManagedBodyWorkerFactory
{
    ManagedBodyWorker Create(ManagedLayoutFork fork);
}

internal sealed class ManagedBodyWorkerFactory(
    ManagedBodySharedCapabilities shared) : IManagedBodyWorkerFactory
{
    public ManagedBodyWorker Create(ManagedLayoutFork fork) =>
        ManagedBodyWorkerCompositionRoot.Create(shared, fork);
}

/// <summary>Composes one private body-emission graph from supplied capabilities.</summary>
internal static class ManagedBodyWorkerCompositionRoot
{
    internal static ManagedBodyWorker Create(
        ManagedBodySharedCapabilities shared, ManagedLayoutFork fork)
    {
        ArgumentNullException.ThrowIfNull(fork);
        var logger = new MethodBufferedLogger(shared.Logger);
        var recording = shared.Units is null ? null : new ManagedBodyRecording(new(), new(), new());
        ICompiledUnitRestorer? restorer = null;
        var registrations = new ServiceCollection();
        if (recording is null)
        {
            registrations.AddWasmModuleEmission(
                shared.Types, shared.TypeDefinitions, shared.Fields,
                shared.Methods, shared.Symbols, shared.TypeClassifier,
                shared.Intrinsics, shared.TargetLayout, fork.Values,
                shared.TypeLayouts, fork.Fields, shared.StaticFields,
                shared.StaticData, shared.MemberDescriptors, shared.RuntimeObjects,
                shared.ExceptionObjects, shared.TypeDescriptors, logger);
        }
        else
        {
            var dependencies = recording.Dependencies;
            var values = new RecordingValueLayoutProvider(fork.Values, dependencies);
            var types = new RecordingTypeLayoutProvider(shared.TypeLayouts, dependencies);
            var fields = new RecordingInstanceFieldLayoutProvider(fork.Fields, dependencies);
            var nullables = new NullableTypeResolver();
            var comparedFields = new RecordingValueTypeEqualityFieldPlanner(
                new ValueTypeEqualityFieldPlanner(
                    new StructComparisonPlanner(shared.TypeDefinitions, shared.Fields, shared.Methods, nullables),
                    new StructFieldMethodResolver(shared.TypeDefinitions, shared.Methods, nullables), fields, values),
                dependencies);
            var statics = new RecordingStaticFieldLayoutProvider(shared.StaticFields, dependencies);
            var data = new RecordingStaticDataLayout(shared.StaticData, dependencies);
            var descriptors = new RecordingMemberDescriptorLayout(shared.MemberDescriptors, dependencies);
            var exceptions = new RecordingManagedExceptionObjectProvider(shared.ExceptionObjects, dependencies);
            var typeDescriptors = new RecordingTypeDescriptorSource(shared.TypeDescriptors, dependencies);
            registrations.AddWasmModuleEmission(
                shared.Types, shared.TypeDefinitions, shared.Fields,
                shared.Methods, shared.Symbols, shared.TypeClassifier,
                shared.Intrinsics, shared.TargetLayout, values, types, fields, statics,
                data, descriptors, shared.RuntimeObjects, exceptions, typeDescriptors, logger);
            restorer = new CompiledUnitRestorer(shared.Units!,
                new UnitQueryReplayer(dependencies, asking =>
                    {
                        dependencies.Begin();
                        try
                        {
                            asking();
                        }
                        finally
                        {
                            _ = dependencies.End();
                        }
                        return dependencies.Answers;
                    }, types, values, fields, comparedFields, statics, data, descriptors, exceptions, typeDescriptors,
                    shared.TypeDefinitions, shared.Fields, new UnitTypeResolver(shared.Fields)),
                new UnitCodeRenumberer(new ProgramNumberOrderer()), new UnitBodyRewriter());
            registrations.AddSingleton<IValueTypeEqualityFieldPlanner>(comparedFields);
            registrations.AddSingleton<IIntegerConstantLog>(recording.Integers);
            registrations.AddSingleton<INumberOrderLog>(recording.Orders);
            registrations.AddSingleton<IProgramNumberOrderer>(new RecordingProgramNumberOrderer(new ProgramNumberOrderer(), recording.Orders));
        }
        if (shared.ComparedFields is { } answered)
            registrations.AddSingleton(answered);
        if (shared.Barebones)
            registrations.UseBarebonesBodies();
        if (shared.BarebonesExceptions)
            registrations.UseBarebonesExceptions();
        if (shared.TakesEdits)
            registrations.UsePatchedProgramBodies();
        if (shared.Structuring is { } structuring)
            registrations.AddSingleton(structuring);
        var provider = registrations.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true,
            });
        var worker = Resolve(provider, provider, logger, recording);
        if (restorer is null) return worker;
        ManagedBodyReplay? replay = null;
        if (shared.Units!.Replay is { } unitReplay)
            replay = new(Beside(worker, () => Create(unitReplay.Capabilities(shared), unitReplay.Fork)), unitReplay);
        return new ManagedBodyWorker(provider, worker.Ordinary, worker.Constructed, worker.SharedDispatches, worker.StaticInitializers, worker.AddedTypeObjects, worker.AddedDelegates, worker.AddedFilters, worker.Logger)
        {
            Recording = recording,
            Restorer = restorer,
            VerifiesUnits = shared.Units.Verifies,
            Replay = replay,
        };
    }

    // What is built beside a worker; if it cannot be, the worker is released with it.
    internal static T Beside<T>(IDisposable worker, Func<T> build)
    {
        try
        {
            return build();
        }
        catch
        {
            worker.Dispose();
            throw;
        }
    }

    internal static ManagedBodyWorker Resolve(
        ServiceProvider provider,
        IDisposable owner,
        MethodBufferedLogger logger,
        ManagedBodyRecording? recording = null)
    {
        try
        {
            return new(owner,
                provider.GetRequiredService<IManagedDefinitionFunctionAppender>(),
                provider.GetRequiredService<IConstructedMethodFunctionAppender>(),
                provider.GetRequiredService<ISharedVirtualDispatchFunctionAppender>(),
                provider.GetRequiredService<IStaticInitializerFunctionEmitter>(),
                provider.GetRequiredService<IAddedTypeObjectFunctionEmitter>(),
                provider.GetRequiredService<IAddedDelegateFunctionEmitter>(),
                provider.GetRequiredService<IAddedFilterFunctionEmitter>(),
                logger)
            {
                Recording = recording,
            };
        }
        catch
        {
            owner.Dispose();
            throw;
        }
    }
}

internal sealed class ManagedBodyWorker(
    IDisposable provider,
    IManagedDefinitionFunctionAppender ordinary,
    IConstructedMethodFunctionAppender constructed,
    ISharedVirtualDispatchFunctionAppender sharedDispatches,
    IStaticInitializerFunctionEmitter staticInitializers,
    IAddedTypeObjectFunctionEmitter addedTypeObjects,
    IAddedDelegateFunctionEmitter addedDelegates,
    IAddedFilterFunctionEmitter addedFilters,
    MethodBufferedLogger logger) : IDisposable
{
    public IManagedDefinitionFunctionAppender Ordinary { get; } = ordinary;
    public IConstructedMethodFunctionAppender Constructed { get; } = constructed;
    // Only a hot-reload patch writes these beside its methods; a module's come from its generated functions.
    public ISharedVirtualDispatchFunctionAppender SharedDispatches { get; } = sharedDispatches;
    public IStaticInitializerFunctionEmitter StaticInitializers { get; } = staticInitializers;
    public IAddedTypeObjectFunctionEmitter AddedTypeObjects { get; } = addedTypeObjects;
    public IAddedDelegateFunctionEmitter AddedDelegates { get; } = addedDelegates;
    public IAddedFilterFunctionEmitter AddedFilters { get; } = addedFilters;
    public MethodBufferedLogger Logger { get; } = logger;
    // Records the current method when compiled units are on.
    public ManagedBodyRecording? Recording { get; init; }
    // Restores a method from its compiled unit when the unit is still valid.
    public ICompiledUnitRestorer? Restorer { get; init; }
    // Emits restored methods as well, to prove their units sound.
    public bool VerifiesUnits { get; init; }
    // Emits each method again against the last compile's answers, to prove the replay sound.
    public ManagedBodyReplay? Replay { get; init; }

    public void Dispose()
    {
        Replay?.Worker.Dispose();
        provider.Dispose();
    }
}

/// <summary>A worker that emits against the last compile's answers, and that compile.</summary>
internal sealed record ManagedBodyReplay(ManagedBodyWorker Worker, UnitReplay Units);
