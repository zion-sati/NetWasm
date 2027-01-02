// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.Logging;
using NetWasm.Extensions.Logging.Abstractions;

namespace NetWasm.Compiler.Wasm.Tests.Batches;

internal static class BatchFixtures
{
    internal static readonly EntityKey Key = new(new AssemblyIdentity("Program"), 0x06000001);

    internal static readonly StructuredMethod Method = new(
        new(new(Key, new(Key.Assembly, 0x02000001), "Run", true,
                new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), []), 1),
            null, 0, [], [], [new(0, 1, CilOperation.Return, new CilOperand.None())]),
        new(0),
        ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty,
        new([]),
        [], ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
        ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty.Add(0, []));

    internal static readonly MethodRootMap Roots = new(Key, ImmutableDictionary<RootSource, int>.Empty,
        ImmutableDictionary<int, SafepointRootMap>.Empty);

    internal static ManagedBodyEmission Emission(byte[] body,
        Func<WasmFunctionDefinition, WasmFunctionDefinition>? function = null, string environment = "",
        int instructions = 3, int blocks = 1) => new(
        (function ?? (definition => definition))(new("Program_Run", WasmFunctionType.Create(CliValueKind.I4), body)),
        environment, FilterEnvironmentLayout.Empty,
        new("Program::Run", "Program::Run", new(body, instructions, 0, null, "Program::Run", FilterEnvironmentLayout.Empty,
            ImmutableDictionary<int, int>.Empty.Add(0, blocks))));

    internal static ManagedBodySource Source(MethodInstanceModel? instance = null) =>
        new(new("Program::Run"), "record", Method, Roots, Key, instance);

    internal static MethodInstanceModel Instance()
    {
        var definition = Method.Header.Method;
        return new(definition, CliTypeIdentity.Named(Key.Assembly, "", "Program", isValueType: false), [], definition.Signature);
    }

    internal static ManagedBodyWorker Worker(UnitDependencyLog? dependencies = null, ICompiledUnitRestorer? restorer = null,
        bool verifies = false, ManagedBodyReplay? replay = null, ILogger<WasmModuleEmitterFactory>? logger = null,
        IDisposable? owner = null, IManagedDefinitionFunctionAppender? ordinary = null,
        IConstructedMethodFunctionAppender? constructed = null,
        ISharedVirtualDispatchFunctionAppender? sharedDispatches = null,
        IStaticInitializerFunctionEmitter? staticInitializers = null,
        IAddedTypeObjectFunctionEmitter? addedTypeObjects = null,
        IAddedDelegateFunctionEmitter? addedDelegates = null,
        IAddedFilterFunctionEmitter? addedFilters = null) =>
        new(owner ?? new Owner(), ordinary!, constructed!, sharedDispatches!, staticInitializers!, addedTypeObjects!, addedDelegates!, addedFilters!,
            new MethodBufferedLogger(logger ?? NullLogger<WasmModuleEmitterFactory>.Instance))
        {
            Recording = dependencies is null ? null : new(dependencies, new(), new()),
            Restorer = restorer,
            VerifiesUnits = verifies,
            Replay = replay,
        };

    internal static UnitReplay Replay(IFunctionIndexResolver indices, InstructionModuleTarget? target = null) => new(
        UnitAnswers.Over(UnitStore.Empty, new NoMethods(), new NoFields()),
        new UnitPlans(target ?? EmitterTestSupport.CreateInstructionModuleTarget(), null!,
            new([], new Dictionary<EntityKey, string>(), new HashSet<string>(), new Dictionary<string, ManagedByRefMethodEffects>(), new Dictionary<string, ImmutableArray<string>>())), indices);

    internal sealed class Owner : IDisposable
    {
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }

    internal sealed class SingleBodies(
        Func<ManagedBodyWorker, InstructionModuleTarget, IFunctionIndexResolver, ManagedBodyEmission> emit) : ISingleBodyEmitter
    {
        public ManagedBodyEmission Emit(ManagedBodyWorker worker, ManagedBodySource source, InstructionModuleTarget target,
            IFunctionIndexResolver indices) => emit(worker, target, indices);
    }

    private sealed class NoMethods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }

    private sealed class NoFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();
    }
}
