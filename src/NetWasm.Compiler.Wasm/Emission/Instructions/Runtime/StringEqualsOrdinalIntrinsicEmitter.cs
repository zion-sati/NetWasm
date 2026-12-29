// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

// Two strings of one length are compared 8 characters a round, and of what is left 4, 2 and 1 where the length has that bit. A string
// that differs early, as most that differ do, costs no more than by single characters, and no call or root is needed.
internal sealed class StringEqualsOrdinalIntrinsicEmitter(
    IRuntimeObjectLayout objects,
    IAddressInstructionEmitter addresses) : IRuntimeIntrinsicEmitter
{
    private const int CharactersARound = 8;

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        var left = request.Local(0, CliValueKind.ManagedReference);
        var right = request.Local(1, CliValueKind.ManagedReference);
        var remaining = request.Instruction.Context.NumericTemporaryI4;
        var result = request.Local(0, CliValueKind.I4);

        Get(left);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Load,
            WasmInstructionOperand.Memory(2, (uint)objects.StringLengthOffset)));
        Set(remaining);

        Advance(left, objects.StringDataOffset);
        Advance(right, objects.StringDataOffset);

        // Out of the outer block goes the answer, out of the inner one a difference.
        Block(WasmOpcodes.Block);
        Block(WasmOpcodes.Block);
        CompareRounds();
        CompareRest(4, WasmOpcodes.I64Load, WasmOpcodes.I64NotEqual);
        CompareRest(2, WasmOpcodes.I32Load, WasmOpcodes.I32NotEqual);
        CompareRest(1, WasmOpcodes.I32Load16Unsigned, WasmOpcodes.I32NotEqual);
        Integer(1);
        Set(result);
        Branch(WasmOpcodes.Branch, 1);
        Op(WasmOpcodes.End);
        Integer(0);
        Set(result);
        Op(WasmOpcodes.End);

        void CompareRounds()
        {
            Block(WasmOpcodes.Block);
            Block(WasmOpcodes.Loop);
            Get(remaining);
            Integer(CharactersARound);
            Op(WasmOpcodes.I32LessThanSigned);
            Branch(WasmOpcodes.BranchIf, 1);
            Vector(left);
            Vector(right);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.SimdPrefixed, WasmInstructionOperand.Prefixed(WasmSimdOpcodes.V128Xor)));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.SimdPrefixed, WasmInstructionOperand.Prefixed(WasmSimdOpcodes.V128AnyTrue)));
            Branch(WasmOpcodes.BranchIf, 2);
            Advance(left, CharactersARound * sizeof(char));
            Advance(right, CharactersARound * sizeof(char));
            Get(remaining);
            Integer(CharactersARound);
            Op(WasmOpcodes.I32Subtract);
            Set(remaining);
            Branch(WasmOpcodes.Branch, 0);
            Op(WasmOpcodes.End);
            Op(WasmOpcodes.End);
        }

        // Less than a round is left, so each bit of the length is a piece of its own.
        void CompareRest(int characters, byte load, byte differs)
        {
            Block(WasmOpcodes.Block);
            Get(remaining);
            Integer(characters);
            Op(WasmOpcodes.I32And);
            Op(WasmOpcodes.I32EqualZero);
            Branch(WasmOpcodes.BranchIf, 0);
            Load(left, load);
            Load(right, load);
            Op(differs);
            Branch(WasmOpcodes.BranchIf, 1);
            if (characters > 1)
            {
                Advance(left, characters * sizeof(char));
                Advance(right, characters * sizeof(char));
            }
            Op(WasmOpcodes.End);
        }

        void Load(int local, byte load)
        {
            Get(local);
            code.Write(WasmInstruction.WithOperand(load, WasmInstructionOperand.Memory(1, 0)));
        }

        void Vector(int local)
        {
            Get(local);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.SimdPrefixed, WasmInstructionOperand.PrefixedTriple(WasmSimdOpcodes.V128Load, 1, 0)));
        }

        void Advance(int local, int offset)
        {
            Get(local);
            addresses.Emit(code, offset);
            addresses.Emit(code, AddressOperation.Add);
            Set(local);
        }

        void Get(int local) => code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)local)));
        void Set(int local) => code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)local)));
        void Branch(byte opcode, uint depth) => code.Write(WasmInstruction.WithOperand(
            opcode,
            WasmInstructionOperand.Unsigned(depth)));
        void Block(byte opcode) => code.Write(WasmInstruction.WithOperand(
            opcode,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        void Integer(int value) => code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant,
            WasmInstructionOperand.Signed(value)));
        void Op(byte opcode) => code.Write(WasmInstruction.NoOperand(opcode));
    }
}
