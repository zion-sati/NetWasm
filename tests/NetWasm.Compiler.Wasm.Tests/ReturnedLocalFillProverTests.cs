// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// The instructions before a returned local's return write every byte of it before any read of it, and take its address
// only for uses that keep none of it. Each address (each copy dup makes, too) is judged where it is consumed, and an
// address an instruction of unknown effect drops stays unconsumed.
public sealed class ReturnedLocalFillProverTests
{
    private static readonly CliTypeIdentity Impl = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "", "Impl", isValueType: true);
    private static readonly CilOperand Local = new CilOperand.Index(0);
    private static readonly CilOperand Field = new CilOperand.Entity(Key(0x04000001));

    [Fact]
    public void RejectsAMissingMethod() =>
        Assert.Throws<ArgumentNullException>(() => Prover().Fills(null!, [I(0, CilOperation.Nop)], 0, 0, Impl));

    [Fact]
    public void RejectsAMissingType()
    {
        var (method, instructions) = Body((I(0, CilOperation.LoadLocal, Local), 0));

        Assert.Throws<ArgumentNullException>(() => Prover().Fills(method, instructions, 0, 0, null!));
    }

    // ldloca V; initobj; ldloc V.
    [Fact]
    public void InitobjFillsTheLocal() =>
        Assert.True(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.InitializeObject), 1),
            (I(2, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; ldc; stfld <low>; ldloca V; ldflda <high>; initobj; ldloc V: a store and a field's initobj.
    [Fact]
    public void FieldWritesFillTheLocal() =>
        Assert.True(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.LoadInt64), 1),
            (I(2, CilOperation.StoreField, Field), 2), (I(3, CilOperation.LoadLocalAddress, Local), 0),
            (I(4, CilOperation.LoadFieldAddress, Field), 1), (I(5, CilOperation.InitializeObject), 1), (I(6, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; ldc; stfld <low>; ldloc V: the high bytes stay unwritten.
    [Fact]
    public void ALocalPartlyWrittenIsNotFilled() =>
        Assert.False(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.LoadInt64), 1),
            (I(2, CilOperation.StoreField, Field), 2), (I(3, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; ldfld <low>; pop; ldloca V; initobj; ldloc V: the read comes before any write.
    [Fact]
    public void AReadOfBytesNotYetWrittenIsRefused() =>
        Assert.False(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.LoadField, Field), 1),
            (I(2, CilOperation.Pop), 1), (I(3, CilOperation.LoadLocalAddress, Local), 0), (I(4, CilOperation.InitializeObject), 1),
            (I(5, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; initobj; ldloca V; ldfld <low>; pop; ldloc V.
    [Fact]
    public void AReadOfWrittenBytesIsTaken() =>
        Assert.True(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.InitializeObject), 1),
            (I(2, CilOperation.LoadLocalAddress, Local), 0), (I(3, CilOperation.LoadField, Field), 1), (I(4, CilOperation.Pop), 1),
            (I(5, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; dup; initobj; initobj; ldloc V: both copies are consumed.
    [Fact]
    public void EachCopyADupMakesIsJudgedWhereItIsConsumed() =>
        Assert.True(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.Duplicate), 1),
            (I(2, CilOperation.InitializeObject), 2), (I(3, CilOperation.InitializeObject), 1), (I(4, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; initobj; ldloc V; pop; ldloc V: only ldloca may refer to V before its return.
    [Fact]
    public void ALoadOfTheLocalBeforeItsReturnIsRefused() =>
        Assert.False(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.InitializeObject), 1),
            (I(2, CilOperation.LoadLocal, Local), 0), (I(3, CilOperation.Pop), 1), (I(4, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; initobj; ldloc 1; stloc V; ldloc V.
    [Fact]
    public void AStoreToTheLocalIsRefused() =>
        Assert.False(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.InitializeObject), 1),
            (I(2, CilOperation.LoadLocal, new CilOperand.Index(1)), 0), (I(3, CilOperation.StoreLocal, Local), 1),
            (I(4, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; initobj; ldloca V; ldobj; pop; ldloc V: the classifier does not take ldobj, though every byte is written.
    [Fact]
    public void AUseTheClassifierRefusesIsRefused() =>
        Assert.False(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.InitializeObject), 1),
            (I(2, CilOperation.LoadLocalAddress, Local), 0), (I(3, CilOperation.LoadObject), 1), (I(4, CilOperation.Pop), 1),
            (I(5, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; ldflda <high>; initobj; ldloc V: the field's address names its 8 bytes alone, so the low 8 stay unwritten.
    [Fact]
    public void AFieldAddressCarriesOnlyItsFieldsBytes() =>
        Assert.False(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.LoadFieldAddress, Field), 1),
            (I(2, CilOperation.InitializeObject), 1), (I(3, CilOperation.LoadLocal, Local), 0)));

    // pop; ldloca V; initobj; ldloc V: the returning block is entered with a value on the stack, which pop takes.
    [Fact]
    public void TheWalkStartsFromTheBlocksEntryStack() =>
        Assert.True(Fills((I(0, CilOperation.Pop), 1), (I(1, CilOperation.LoadLocalAddress, Local), 0),
            (I(2, CilOperation.InitializeObject), 1), (I(3, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; calli; ldloca V; initobj; ldloc V: calli drops the first address from view, so it is never consumed.
    [Fact]
    public void AnAddressAnInstructionOfUnknownEffectDropsStaysUnconsumed() =>
        Assert.False(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.CallIndirect), 1),
            (I(2, CilOperation.LoadLocalAddress, Local), 0), (I(3, CilOperation.InitializeObject), 1), (I(4, CilOperation.LoadLocal, Local), 0)));

    // ldc; calli; ldloca V; initobj; ldloc V: the walk resumes at the next instruction's entry stack.
    [Fact]
    public void AnInstructionOfUnknownEffectDroppingNoAddressIsPassed() =>
        Assert.True(Fills((I(0, CilOperation.LoadInt32), 0), (I(1, CilOperation.CallIndirect), 1),
            (I(2, CilOperation.LoadLocalAddress, Local), 0), (I(3, CilOperation.InitializeObject), 1), (I(4, CilOperation.LoadLocal, Local), 0)));

    // calli; pop; ldloca V; initobj; ldloc V: calli leaves a value the walk cannot see pushed; the next entry stack has it.
    [Fact]
    public void AnInstructionOfUnknownEffectLeavesTheNextInstructionsEntryStack() =>
        Assert.True(Fills((I(0, CilOperation.CallIndirect), 0), (I(1, CilOperation.Pop), 1),
            (I(2, CilOperation.LoadLocalAddress, Local), 0), (I(3, CilOperation.InitializeObject), 1), (I(4, CilOperation.LoadLocal, Local), 0)));

    // ldloca V; initobj; ldloca V; ldloc V: an address is still on the stack at the return.
    [Fact]
    public void AnAddressLeftOnTheStackIsRefused() =>
        Assert.False(Fills((I(0, CilOperation.LoadLocalAddress, Local), 0), (I(1, CilOperation.InitializeObject), 1),
            (I(2, CilOperation.LoadLocalAddress, Local), 0), (I(3, CilOperation.LoadLocal, Local), 1)));

    // Whether the instructions fill local 0, an Impl, before the last of them, its return.
    private static bool Fills(params (CilInstruction Instruction, int Height)[] body)
    {
        var (method, instructions) = Body(body);
        return Prover().Fills(method, instructions, 0, instructions.Length - 1, Impl);
    }

    // One method of these instructions, each entered with that many values on the stack.
    private static (StructuredMethod Method, ImmutableArray<CilInstruction> Instructions) Body(
        params (CilInstruction Instruction, int Height)[] body)
    {
        ImmutableArray<CilInstruction> instructions = [.. body.Select(entry => entry.Instruction)];
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Make", true, new MethodSignatureModel(Impl, []), 1);
        var method = new StructuredMethod(new(definition, null, 4, [CliValueKind.ValueType], [Impl], instructions), new(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty, StructuredSequence.Empty, [], [], [])
        {
            InstructionEntryStacks = body.ToImmutableDictionary(entry => entry.Instruction.Offset,
                entry => Enumerable.Repeat(CliValueKind.ManagedAddress, entry.Height).ToImmutableArray()),
        };
        return (method, instructions);
    }

    private static ReturnedLocalFillProver Prover() => new(new Effects(), new Uses(), new Values());

    // The table's effects; calli's is unknown.
    private sealed class Effects : IInstructionStackEffectResolver
    {
        public (int Pops, int Pushes)? Resolve(CilInstruction instruction) =>
            instruction.Operation == CilOperation.CallIndirect ? null : CilStackEffects.Of(instruction);
    }

    // Of the 16 bytes an address names, a field store writes and a field load reads the low 8, and a field address names
    // the high 8; initobj writes them all and dup pushes them again. Nothing else takes them.
    private sealed class Uses : IReturnBufferAddressUseClassifier
    {
        public AddressUse? Classify(CilInstruction consumer, int depth, ByteRange range) => consumer.Operation switch
        {
            CilOperation.InitializeObject => new AddressUse(AddressUseKind.Write, range),
            CilOperation.Duplicate => new AddressUse(AddressUseKind.Push, range),
            CilOperation.StoreField => new AddressUse(AddressUseKind.Write, new(range.Offset, 8)),
            CilOperation.LoadField => new AddressUse(AddressUseKind.Read, new(range.Offset, 8)),
            CilOperation.LoadFieldAddress => new AddressUse(AddressUseKind.Push, new(range.Offset + 8, 8)),
            _ => null,
        };
    }

    private sealed class Values : IValueLayoutProvider
    {
        public ValueLayout GetValueLayout(CliTypeIdentity type) => new(type, 16, 8, []);
    }
}
