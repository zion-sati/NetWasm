// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

public sealed class LibraryAllocationTests
{
    private static readonly ObjectAllocationPolicy Policy = new(new(WasmModuleProfile.CoreApplication, false), Inline: false)
    {
        Library = new(OptionalFunctionIndex.At(5), OptionalFunctionIndex.At(6)),
    };

    // AllocateObject(nuint size, int typeId).
    [Fact]
    public void AnObjectIsAllocatedByTheLibrary()
    {
        var code = new RecordingInstructionWriter();

        new LibraryObjectAllocationCallEmitter(Addresses).Emit(code, Policy, new ObjectLayout(9, 24, []));

        Assert.Equal([WasmOpcodes.I32Constant, WasmOpcodes.I32Constant, WasmOpcodes.Call],
            code.ToInstructions().Select(static instruction => instruction.Opcode));
        Assert.Equal(WasmInstructionOperand.Unsigned(5), code.ToInstructions()[^1].Operand);
    }

    // AllocateArray(int length, nuint elementSize, int typeId, int elementTypeId), after the length on the stack.
    [Fact]
    public void AnArrayIsAllocatedByTheLibrary()
    {
        var code = new RecordingInstructionWriter();

        new LibraryArrayAllocationCallEmitter(Addresses).Emit(code, Policy, new ArrayAllocation(new(ProgramNumberKind.Type, 9), new(ProgramNumberKind.Type, 10), 4, false));

        Assert.Equal([WasmOpcodes.I32Constant, WasmOpcodes.I32Constant, WasmOpcodes.I32Constant, WasmOpcodes.Call],
            code.ToInstructions().Select(static instruction => instruction.Opcode));
        Assert.Equal(WasmInstructionOperand.Unsigned(6), code.ToInstructions()[^1].Operand);
    }

    // Only the library's own ObjectAllocator allocates: another of its types may have methods of those names, and so may the program.
    [Theory]
    [InlineData("NetWasm.CoreLib", "ObjectAllocator", true)]
    [InlineData("NetWasm.CoreLib", "Other", false)]
    [InlineData("App", "ObjectAllocator", false)]
    public void TheLibrarysMethodsAreFoundByTheirTypeAndName(string assembly, string type, bool found)
    {
        var both = Methods(assembly, "AllocateObject", "AllocateArray", "Allocate");
        var functions = new FunctionIndexMap(both.Keys.ToImmutableDictionary(static key => key, static key => new WasmFunctionIndex(key.MetadataToken & 0xff)), [], [], []);
        var planner = new LibraryAllocationFunctionPlanner(new OneType(type));

        Assert.Equal(found ? new(OptionalFunctionIndex.At(1), OptionalFunctionIndex.At(2)) : new LibraryAllocationFunctions(OptionalFunctionIndex.Missing, OptionalFunctionIndex.Missing),
            planner.Plan(both, functions));
        // A program that makes no array has no function for it.
        Assert.Equal(OptionalFunctionIndex.Missing, planner.Plan(Methods(assembly, "AllocateObject"), functions).Array);
        Assert.Equal(OptionalFunctionIndex.Missing, planner.Plan(both, new([], [], [], [])).Object);
    }

    // Emission calls it where a new exception leaves a clean-up, which no code of the program does.
    [Theory]
    [InlineData("NetWasm.CoreLib", "ThrownExceptions", true)]
    [InlineData("NetWasm.CoreLib", "Other", false)]
    [InlineData("App", "ThrownExceptions", false)]
    public void TheEndOfAReplacedExceptionIsFoundByItsTypeAndName(string assembly, string type, bool found)
    {
        var methods = Methods(assembly, "Count", "Release");
        var functions = new FunctionIndexMap(methods.Keys.ToImmutableDictionary(static key => key, static key => new WasmFunctionIndex(key.MetadataToken & 0xff)), [], [], []);

        var planned = new LibraryAllocationFunctionPlanner(new OneType(type)).Plan(methods, functions);

        Assert.Equal(found ? OptionalFunctionIndex.At(2) : OptionalFunctionIndex.Missing, planned.ThrownExceptionRelease);
    }

    // The library's method has stopped a program whose memory ran out.
    [Fact]
    public void WhatTheLibraryReturnsIsNotChecked()
    {
        var code = new RecordingInstructionWriter();

        new NoAllocationFailureCheck().Emit(code, 1, OptionalFunctionIndex.Missing);

        Assert.Empty(code.ToInstructions());
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        Assert.Throws<ArgumentNullException>("addresses", () => new LibraryObjectAllocationCallEmitter(null!));
        Assert.Throws<ArgumentNullException>("addresses", () => new LibraryArrayAllocationCallEmitter(null!));
        Assert.Throws<ArgumentNullException>("code", () => { new LibraryObjectAllocationCallEmitter(Addresses).Emit(null!, Policy, default); });
        Assert.Throws<ArgumentNullException>("code", () => { new LibraryArrayAllocationCallEmitter(Addresses).Emit(null!, Policy, default); });
        Assert.Throws<ArgumentNullException>("types", () => new LibraryAllocationFunctionPlanner(null!));
    }

    private static Dictionary<EntityKey, StructuredMethod> Methods(string assembly, params string[] names) => names.Select((name, index) =>
    {
        var definition = new MethodDefinitionModel(new(new(assembly), 0x06000001 + index), new(new(assembly), 0x02000001), name, true, MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new StructuredMethod(new(definition, null, 0, [], [], []), new(0), ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty, new([]), [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
    }).ToDictionary(static method => method.Header.Method.Key);

    private sealed class OneType(string name) : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "NetWasm", name, false, [], []);
    }

    private static AddressInstructionEmitter Addresses => new(new RecordingLayoutProvider());
}
