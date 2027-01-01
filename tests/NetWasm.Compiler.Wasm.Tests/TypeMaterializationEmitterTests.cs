// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class TypeMaterializationEmitterTests
{
    [Fact]
    public void TypeIdBecomesManagedTypeReferenceThroughNamedRuntimeImport()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var request = CreateInstructionRequest(
            CilOperation.MaterializeType,
            [CliValueKind.I4],
            maxStack: 1);
        var emitter = CreateEmitter();
        var command = ((IInstructionCommandProvider)emitter).Commands.Single(item =>
            item.Operation == CilOperation.MaterializeType);

        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        Assert.Equal([CliValueKind.ManagedReference], request.Stack);
        Assert.True(GetCodeBytes(request).AsSpan().IndexOf(
            [WasmOpcodes.Call, (byte)imports.Resolve(RuntimeImportSymbol.GetTypeObject)]) >= 0);
    }

    [Theory]
    [InlineData(CilOperation.MaterializeType, CliValueKind.I4)]
    [InlineData(CilOperation.GetObjectType, CliValueKind.ManagedReference)]
    public void CommandsMaterializeManagedTypeReferences(
        CilOperation operation,
        CliValueKind inputKind)
    {
        var emitter = CreateEmitter();
        var request = CreateInstructionRequest(operation, [inputKind], maxStack: 1);
        var command = ((IInstructionCommandProvider)emitter).Commands.Single(item =>
            item.Operation == operation);

        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        Assert.Equal([CliValueKind.ManagedReference], request.Stack);
    }

    // typeof names its type, so it loads that type's static Type object: no
    // runtime call, no allocation check and no roots to publish.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ConstantMaterializationLoadsTheStaticTypeObject(WasmTarget target)
    {
        var type = CliTypeIdentity.Named(Assembly, "Test", "Named", isValueType: false);
        var emitter = CreateEmitter(target,
            typeObjects: ImmutableDictionary<string, int>.Empty.Add(type.CanonicalName, 512));
        var request = CreateInstructionRequest(CilOperation.MaterializeType, [CliValueKind.I4],
            new CilOperand.TypeIdentity(type), maxStack: 1);
        var command = ((IInstructionCommandProvider)emitter).Commands.Single(item =>
            item.Operation == CilOperation.MaterializeType);

        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.Equal([CliValueKind.ManagedReference], request.Stack);
        Assert.Equal(
            WasmInstruction.Constant(new ProgramNumber(ProgramNumberKind.TypeObject, 512), wide: target == WasmTarget.Wasm64), instructions[0]);
        Assert.Equal(WasmOpcodes.LocalSet, instructions[1].Opcode);
        Assert.Equal(2, instructions.Length);
    }

    // GetType on a receiver of one possible type checks it for null, then uses
    // the type's static Type object without reading the header or calling.
    [Fact]
    public void ExactObjectTypeChecksForNullAndLoadsTheStaticTypeObject()
    {
        var type = CliTypeIdentity.Named(Assembly, "Test", "Leaf", isValueType: false);
        var imports = WasmRuntimeImports.CreateCatalog();
        var emitter = CreateEmitter(typeObjects: ImmutableDictionary<string, int>.Empty.Add(type.CanonicalName, 768));
        var request = CreateInstructionRequest(CilOperation.GetObjectType, [CliValueKind.ManagedReference],
            new CilOperand.ExactType(type), maxStack: 1);
        var command = ((IInstructionCommandProvider)emitter).Commands.Single(item =>
            item.Operation == CilOperation.GetObjectType);

        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.Equal([CliValueKind.ManagedReference], request.Stack);
        Assert.Equal(WasmOpcodes.If, instructions[2].Opcode);
        Assert.Contains(WasmInstruction.Constant(new ProgramNumber(ProgramNumberKind.TypeObject, 768), wide: false), instructions);
        Assert.DoesNotContain(instructions, instruction => instruction.Opcode == WasmOpcodes.I32Load ||
            instruction == WasmInstruction.WithOperand(WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)imports.Resolve(RuntimeImportSymbol.GetTypeObject))));
    }

    // GetType on a receiver of unknown type reads the runtime's Type object cache
    // at the receiver's type id, through the word the runtime initializer fills,
    // and asks the runtime only in the branch where the cache or entry is empty.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void DynamicObjectTypeReadsTheTypeObjectCacheBeforeAskingTheRuntime(WasmTarget target)
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var emitter = CreateEmitter(target, typeObjectCache: 1024);
        var request = CreateInstructionRequest(CilOperation.GetObjectType, [CliValueKind.ManagedReference], maxStack: 1);
        var command = ((IInstructionCommandProvider)emitter).Commands.Single(item =>
            item.Operation == CilOperation.GetObjectType);

        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions().ToList();
        var word = instructions.IndexOf(
            WasmInstruction.Constant(new ProgramNumber(ProgramNumberKind.TypeObjectCache, 1024), wide: target == WasmTarget.Wasm64));
        var lookup = instructions.IndexOf(WasmInstruction.WithOperand(WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)imports.Resolve(RuntimeImportSymbol.GetTypeObject))));
        Assert.InRange(word, 0, lookup - 1);
        Assert.Contains(WasmInstruction.NoOperand(WasmOpcodes.Else), instructions[lookup..]);
        Assert.Equal([CliValueKind.ManagedReference], request.Stack);
    }

    // A shared array type the program lays out no object for has no type id, so a plan of only such types adds no shared
    // array path: GetType reads as it does without one.
    [Fact]
    public void ASharedArrayPlanOfTypesWithoutObjectsAddsNothing()
    {
        var shared = CliTypeIdentity.Named(Assembly, "Test", "SharedArray", isValueType: false);
        var typeOf = new MethodInstanceModel(new MethodDefinitionModel(new(Assembly, 0x06000042), new(Assembly, 0x02000042), "TypeOf",
            true, MethodSignatureModel.Create(CliValueKind.ManagedReference, CliValueKind.ManagedReference), 1), shared, [],
            MethodSignatureModel.Create(CliValueKind.ManagedReference, CliValueKind.ManagedReference));
        IReadOnlyList<WasmInstruction> Emitted(bool plan)
        {
            var emitter = CreateEmitter(typesWithoutObjectLayout: [shared.CanonicalName]);
            var request = CreateInstructionRequest(CilOperation.GetObjectType, [CliValueKind.ManagedReference], maxStack: 1);
            var code = (RecordingInstructionWriter)GetCodeWriter(request);
            if (plan) request = request with { Target = request.Target with { SharedArrays = new SharedArrayPlan([shared], typeOf) } };
            ((IInstructionCommandProvider)emitter).Commands.Single(item => item.Operation == CilOperation.GetObjectType)
                .Emit(request, code, CreateFunctionIndexResolver());
            return code.ToInstructions();
        }

        Assert.Equal(Emitted(plan: false), Emitted(plan: true));
    }

    // Without its static object a constant materialization has no safe fallback:
    // it is not a safepoint, so the allocating runtime call would leave roots unpublished.
    [Fact]
    public void ConstantMaterializationWithoutAStaticTypeObjectIsACompilerError()
    {
        var type = CliTypeIdentity.Named(Assembly, "Test", "Named", isValueType: false);
        var emitter = CreateEmitter();
        var request = CreateInstructionRequest(CilOperation.MaterializeType, [CliValueKind.I4],
            new CilOperand.TypeIdentity(type), maxStack: 1);
        var command = ((IInstructionCommandProvider)emitter).Commands.Single(item =>
            item.Operation == CilOperation.MaterializeType);

        var error = Assert.Throws<CompilerException>(() =>
            command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver()));
        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
    }

    [Fact]
    public void CommandsRejectMissingRequests()
    {
        var emitter = CreateEmitter();

        foreach (var command in ((IInstructionCommandProvider)emitter).Commands)
        {
            Assert.Throws<ArgumentNullException>(() => command.Emit(
                null!,
                new RecordingInstructionWriter(),
                CreateFunctionIndexResolver()));
        }
    }

    // The type table's address, at the target's address width: CoreLib reads the table in place.
    [Theory]
    [InlineData(WasmTarget.Wasm32, WasmOpcodes.I32Constant)]
    [InlineData(WasmTarget.Wasm64, WasmOpcodes.I64Constant)]
    public void TypeFactsPushTheTypeTableAddress(WasmTarget target, byte constant)
    {
        var request = CreateInstructionRequest(
            CilOperation.GetTypeFacts,
            [],
            maxStack: 1);
        var emitter = CreateEmitter(target);

        emitter.Emit(request);

        Assert.Equal([CliValueKind.NativeInt], request.Stack);
        var bytes = GetCodeBytes(request);
        Assert.Equal(constant, bytes[0]);
        Assert.DoesNotContain(WasmOpcodes.I32Load, bytes);
        Assert.DoesNotContain(WasmOpcodes.I64Load, bytes);
    }

    [Fact]
    public void TypeFactsLookupRejectsMissingFinalizedPlan()
    {
        var request = CreateInstructionRequest(
            CilOperation.GetTypeFacts,
            [],
            maxStack: 1);
        var emitter = CreateEmitter(typeFacts: false);

        var exception = Assert.Throws<CompilerException>(() => emitter.Emit(request));

        Assert.Equal(DiagnosticCode.RuntimeContract, exception.Diagnostic.Code);
    }

    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void ConstrainedObjectTypeMaterializesFromValueOrReferenceReceivers(
        bool isValueType,
        WasmTarget target)
    {
        var constrainedType = CliTypeIdentity.Named(
            new AssemblyIdentity("in-memory"),
            "Test",
            isValueType ? "Value" : "Reference",
            isValueType);
        var request = CreateInstructionRequest(
            CilOperation.GetObjectType,
            [CliValueKind.ManagedAddress],
            new CilOperand.TypeIdentity(constrainedType),
            CreateMethodEmissionContext(1));
        var emitter = CreateEmitter(target);

        emitter.Emit(request);

        Assert.Equal([CliValueKind.ManagedReference], request.Stack);
        Assert.Contains(
            GetCodeBytes(request),
            opcode => opcode == (isValueType
                ? WasmOpcodes.I32Constant
                : target == WasmTarget.Wasm32
                    ? WasmOpcodes.I32Load
                    : WasmOpcodes.I64Load));
    }

    private static TypeMaterializationEmitter CreateEmitter(
        WasmTarget target = WasmTarget.Wasm32,
        bool typeFacts = true,
        ImmutableDictionary<string, int>? typeObjects = null,
        int typeObjectCache = 0,
        ImmutableHashSet<string>? typesWithoutObjectLayout = null)
    {
        var layouts = new RecordingLayoutProvider(
            target == WasmTarget.Wasm32
                ? WasmTargetLayout.Wasm32
                : WasmTargetLayout.Wasm64)
        {
            TypeTableAddress = new(ProgramNumberKind.TypeTable, typeFacts ? 160 : 0),
            TypeObjectAddresses = Lookups.Of((typeObjects ?? ImmutableDictionary<string, int>.Empty).ToImmutableDictionary(
                pair => pair.Key, pair => new ProgramNumber(ProgramNumberKind.TypeObject, pair.Value))),
            TypeObjectCacheAddress = new(ProgramNumberKind.TypeObjectCache, typeObjectCache),
            TypesWithoutObjectLayout = typesWithoutObjectLayout ?? [],
        };
        var imports = WasmRuntimeImports.CreateCatalog();
        return new TypeMaterializationEmitter(
            layouts,
            new AddressInstructionEmitter(layouts),
            layouts,
            layouts,
            imports,
            new ImplicitExceptionEmitter(layouts),
            new NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation.AllocationFailureCheckEmitter(new AddressInstructionEmitter(layouts), new ImplicitExceptionEmitter(layouts)),
            new CilTypeOperandResolver(new NoTypeIdentities()));
    }

    private sealed class NoTypeIdentities : ICilTypeIdentityResolver
    {
        public CliTypeIdentity Resolve(EntityKey key) => throw new InvalidOperationException();
    }
}
