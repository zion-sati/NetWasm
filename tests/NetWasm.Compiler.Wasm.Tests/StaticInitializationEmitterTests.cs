// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class StaticInitializationEmitterTests
{
    private static readonly WasmTarget[] Targets = [WasmTarget.Wasm32, WasmTarget.Wasm64];
    private static readonly bool[] BooleanValues = [false, true];

    public static IEnumerable<object[]> InitializationTriggers =>
        from target in Targets
        from constructed in BooleanValues
        from beforeFieldInit in BooleanValues
        from methodCall in BooleanValues
        select new object[] { target, constructed, beforeFieldInit, methodCall };

    [Theory]
    [MemberData(nameof(InitializationTriggers))]
    public void BeforeFieldInitGuardsTriggerOnlyForFieldAccessEvenWhenAlreadyPlanned(
        WasmTarget target, bool constructed, bool beforeFieldInit, bool methodCall)
    {
        var program = new InitializerProgram(true, beforeFieldInit);
        var owner = CliTypeIdentity.Named(Assembly, "Test", "Owner", false);
        if (constructed) owner = CliTypeIdentity.GenericInstantiation(owner, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);
        var key = constructed ? $"{owner.CanonicalName}::0x{EntryKey.MetadataToken:x8}" : StaticInitializerGuard.KeyFor(EntryKey);
        var data = ModuleDataPlan.Empty with
        {
            StaticInitializerGuards = ImmutableDictionary<string, StaticInitializerGuard>.Empty.Add(key,
                new(240, constructed ? null : EntryKey, constructed ? key : null)
                { FunctionIndex = OptionalFunctionIndex.At(42) }),
        };
        var writer = new RecordingInstructionWriter();
        var emitter = Assert.IsAssignableFrom<IStaticInitializationEmitter>(new StaticInitializationEmitter(new StaticInitializerGuardResolver(program, program),
            new AddressInstructionEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target))), new MarkingRootPublication()));

        var request = new StaticInitializationEmissionRequest(TypeKey, owner, Lookups.Of(data.StaticInitializerGuards), methodCall);
        emitter.Emit(request, writer, new RecordingIndices());

        Assert.Equal(!(beforeFieldInit && methodCall), writer.ToInstructions().Any(item => item.Opcode == WasmOpcodes.Call));
        // The resolver finds a guard exactly when Emit writes one, whose initializer call can collect.
        Assert.Equal(!(beforeFieldInit && methodCall),
            new StaticInitializerGuardResolver(program, program).TryResolve(request, out _));
        if (beforeFieldInit && methodCall) Assert.Empty(writer.ToInstructions());
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void SuccessfulGuardSkipsTheSharedInitializationBoundary(WasmTarget target, bool constructed)
    {
        var program = new InitializerProgram(true);
        var owner = CliTypeIdentity.Named(Assembly, "Test", "Owner", false);
        if (constructed) owner = CliTypeIdentity.GenericInstantiation(owner, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);
        var key = constructed ? $"{owner.CanonicalName}::0x{EntryKey.MetadataToken:x8}" : StaticInitializerGuard.KeyFor(EntryKey);
        var data = ModuleDataPlan.Empty with
        {
            StaticInitializerGuards = ImmutableDictionary<string, StaticInitializerGuard>.Empty.Add(key,
                new(240, constructed ? null : EntryKey, constructed ? key : null)
                { FunctionIndex = OptionalFunctionIndex.At(42) }),
        };
        var indices = new RecordingIndices();
        var writer = new RecordingInstructionWriter();
        var emitter = Assert.IsAssignableFrom<IStaticInitializationEmitter>(new StaticInitializationEmitter(new StaticInitializerGuardResolver(program, program),
            new AddressInstructionEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target))), new MarkingRootPublication()));

        emitter.Emit(new(TypeKey, owner, Lookups.Of(data.StaticInitializerGuards)), writer, indices);

        var instructions = writer.ToInstructions();
        Assert.Equal(new byte[]
        {
            target == WasmTarget.Wasm64 ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant,
            WasmOpcodes.I32Load, WasmOpcodes.I32Constant, WasmOpcodes.I32Equal,
            WasmOpcodes.I32EqualZero, WasmOpcodes.If, WasmOpcodes.Call, WasmOpcodes.End,
        }, instructions.Select(item => item.Opcode));
        Assert.Equal(2, instructions[2].Operand.SignedValue);
        Assert.Equal(42U, instructions[6].Operand.UnsignedValue);
        Assert.Null(indices.Constructed);
        Assert.Null(indices.Direct);
    }

    // The roots of an instruction that leaves them to the initializer are published right before its call.
    [Fact]
    public void AnInstructionsUnpublishedRootsArePublishedBeforeTheInitializerRuns()
    {
        var program = new InitializerProgram(true);
        var guards = Lookups.Of(ImmutableDictionary<string, StaticInitializerGuard>.Empty.Add(StaticInitializerGuard.KeyFor(EntryKey),
            new(240, EntryKey, null) { FunctionIndex = OptionalFunctionIndex.At(42) }));
        var roots = new MarkingRootPublication();
        var writer = new RecordingInstructionWriter();
        var instruction = CreateInstructionRequest(CilOperation.LoadStaticField, []);
        var emitter = new StaticInitializationEmitter(new StaticInitializerGuardResolver(program, program),
            new AddressInstructionEmitter(new RecordingLayoutProvider()), roots);

        emitter.Emit(new(TypeKey, null, guards) { UnpublishedInstruction = instruction }, writer, new RecordingIndices());

        Assert.Same(instruction, Assert.Single(roots.Published));
        Assert.Equal([WasmOpcodes.If, WasmOpcodes.Drop, WasmOpcodes.Call, WasmOpcodes.End],
            writer.ToInstructions().Select(static item => item.Opcode).SkipWhile(static code => code != WasmOpcodes.If));
        Assert.Throws<ArgumentNullException>(() => new StaticInitializationEmitter(new StaticInitializerGuardResolver(program, program),
            new AddressInstructionEmitter(new RecordingLayoutProvider()), null!));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OwnersWithoutAPlannedInitializerDoNotEmitAGuard(bool hasInitializer)
    {
        var program = new InitializerProgram(hasInitializer);
        var indices = new RecordingIndices();
        var writer = new RecordingInstructionWriter();
        var emitter = Assert.IsAssignableFrom<IStaticInitializationEmitter>(new StaticInitializationEmitter(new StaticInitializerGuardResolver(program, program),
            new AddressInstructionEmitter(new RecordingLayoutProvider()), new MarkingRootPublication()));

        emitter.Emit(new(TypeKey, null, Lookups.Of(ModuleDataPlan.Empty.StaticInitializerGuards)), writer, indices);

        Assert.Empty(writer.ToInstructions());
        Assert.Null(indices.Direct);
        Assert.Null(indices.Constructed);
    }

    private sealed class InitializerProgram(bool hasInitializer, bool beforeFieldInit = false) : ITypeRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Test", "Owner", false, [], hasInitializer ? [EntryKey, ConstructorKey] : [ConstructorKey])
            { IsBeforeFieldInit = beforeFieldInit };

        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, TypeKey,
            key == EntryKey ? ".cctor" : "Method", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
    }

    private sealed class RecordingIndices : IFunctionIndexResolver
    {
        public OptionalFunctionIndex ManagedThrowFunction => OptionalFunctionIndex.At(7);

        public ProgramNumber Resolve(FunctionAddress address) => throw new NotSupportedException();

        public int Resolve(InteropImportKey import) => Resolve(import.Method);

        public EntityKey? Direct { get; private set; }
        public string? Constructed { get; private set; }
        public int Resolve(EntityKey method) { Direct = method; return 42; }
        public int Resolve(string method) { Constructed = method; return 42; }
        public int Resolve(MethodInstanceModel method) => throw new InvalidOperationException();
    }
}
