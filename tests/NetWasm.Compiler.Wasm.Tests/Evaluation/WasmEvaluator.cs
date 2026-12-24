// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests.Evaluation;

// Runs the instructions an emitter writes against locals and a memory, so a test can check what the code does rather
// than how it is spelled. Values are their bits, a vector's low lane lowest. Only the instructions the tested emitters
// write are known; any other fails the test.
internal sealed class WasmEvaluator
{
    private readonly IReadOnlyList<WasmInstruction> _code;
    private readonly Dictionary<int, int> _ends = [];
    private readonly Dictionary<int, int> _elses = [];

    public WasmEvaluator(IReadOnlyList<WasmInstruction> code)
    {
        _code = code;
        var open = new Stack<int>();
        for (var position = 0; position < code.Count; position++)
        {
            switch (code[position].Opcode)
            {
                case WasmOpcodes.Block or WasmOpcodes.Loop or WasmOpcodes.If: open.Push(position); break;
                case WasmOpcodes.Else: _elses.Add(open.Peek(), position); break;
                case WasmOpcodes.End: _ends.Add(open.Pop(), position); break;
            }
        }
        Assert.Empty(open);
    }

    public byte[] Memory { get; } = new byte[8192];

    public UInt128[] Locals { get; } = new UInt128[128];

    public Stack<UInt128> Stack { get; } = new();

    // What a call does, given the function's index: it pops its arguments off the stack and pushes its result.
    public Action<uint, WasmEvaluator> Call { get; init; } =
        static (function, _) => throw new InvalidOperationException($"Unexpected call of function {function}.");

    // Whether the code ran into an unreachable, as it does after a call that throws.
    public bool Stopped { get; private set; }

    // Whether the code returned before its end.
    public bool Returned { get; private set; }

    public int PopI32() => unchecked((int)(uint)Stack.Pop());

    public long PopI64() => unchecked((long)(ulong)Stack.Pop());

    public void PushI32(int value) => Stack.Push(unchecked((uint)value));

    public void SetI32(int local, int value) => Locals[local] = unchecked((uint)value);

    public void SetAddress(int local, int value) => Locals[local] = unchecked((uint)value);

    public int I32(int local) => unchecked((int)(uint)Locals[local]);

    public void Write32(int address, int value) => BinaryPrimitives.WriteInt32LittleEndian(Memory.AsSpan(address), value);

    public void Write64(int address, long value) => BinaryPrimitives.WriteInt64LittleEndian(Memory.AsSpan(address), value);

    public void Run()
    {
        // Each open construct's start.
        var labels = new Stack<int>();
        for (var position = 0; position < _code.Count; position++)
        {
            var instruction = _code[position];
            switch (instruction.Opcode)
            {
                case WasmOpcodes.Block or WasmOpcodes.Loop:
                    labels.Push(position);
                    break;
                case WasmOpcodes.If:
                    if (PopI32() != 0) labels.Push(position);
                    else if (_elses.TryGetValue(position, out var otherwise))
                    {
                        labels.Push(position);
                        position = otherwise;
                    }
                    else position = _ends[position];
                    break;
                case WasmOpcodes.Else:
                    position = _ends[labels.Pop()];
                    break;
                case WasmOpcodes.End:
                    labels.Pop();
                    break;
                case WasmOpcodes.Branch:
                    position = Branch(labels, instruction.Operand.UnsignedValue);
                    break;
                case WasmOpcodes.BranchIf:
                    if (PopI32() != 0) position = Branch(labels, instruction.Operand.UnsignedValue);
                    break;
                case WasmOpcodes.Unreachable:
                    Stopped = true;
                    return;
                case WasmOpcodes.Return:
                    Returned = true;
                    return;
                default:
                    Evaluate(instruction);
                    break;
            }
        }
        Assert.Empty(labels);
    }

    private int Branch(Stack<int> labels, uint depth)
    {
        for (var unwound = 0u; unwound < depth; unwound++) labels.Pop();
        if (_code[labels.Peek()].Opcode == WasmOpcodes.Loop) return labels.Peek();
        return _ends[labels.Pop()];
    }

    private void Evaluate(WasmInstruction instruction)
    {
        var operand = instruction.Operand;
        switch (instruction.Opcode)
        {
            case WasmOpcodes.LocalGet: Stack.Push(Locals[operand.UnsignedValue]); break;
            case WasmOpcodes.LocalSet: Locals[operand.UnsignedValue] = Stack.Pop(); break;
            case WasmOpcodes.LocalTee: Locals[operand.UnsignedValue] = Stack.Peek(); break;
            case WasmOpcodes.Call: Call(operand.UnsignedValue, this); break;
            case WasmOpcodes.I32Constant: PushI32(operand.SignedValue); break;
            case WasmOpcodes.I64Constant: Stack.Push(unchecked((ulong)operand.Signed64Value)); break;
            case WasmOpcodes.F32Constant: PushI32(BitConverter.SingleToInt32Bits(operand.Float32Value)); break;
            case WasmOpcodes.F64Constant: Stack.Push(unchecked((ulong)BitConverter.DoubleToInt64Bits(operand.Float64Value))); break;
            case WasmOpcodes.I32Load or WasmOpcodes.F32Load: Load(operand.Offset, 4); break;
            case WasmOpcodes.I64Load or WasmOpcodes.F64Load: Load(operand.Offset, 8); break;
            case WasmOpcodes.I32Load8Unsigned: Load(operand.Offset, 1); break;
            case WasmOpcodes.I32Load16Unsigned: Load(operand.Offset, 2); break;
            case WasmOpcodes.I32Load8Signed: Load(operand.Offset, 1); PushI32((sbyte)PopI32()); break;
            case WasmOpcodes.I32Load16Signed: Load(operand.Offset, 2); PushI32((short)PopI32()); break;
            case WasmOpcodes.I32Store8: Store(operand.Offset, 1); break;
            case WasmOpcodes.I32Store16: Store(operand.Offset, 2); break;
            case WasmOpcodes.I32Store or WasmOpcodes.F32Store: Store(operand.Offset, 4); break;
            case WasmOpcodes.I64Store or WasmOpcodes.F64Store: Store(operand.Offset, 8); break;
            case WasmOpcodes.I32EqualZero: PushI32(PopI32() == 0 ? 1 : 0); break;
            case WasmOpcodes.I64EqualZero: PushI32(PopI64() == 0 ? 1 : 0); break;
            case WasmOpcodes.I32Equal: Narrow(static (left, right) => left == right ? 1 : 0); break;
            case WasmOpcodes.I32LessThanSigned: Narrow(static (left, right) => left < right ? 1 : 0); break;
            case WasmOpcodes.I32LessThanUnsigned: Narrow(static (left, right) => (uint)left < (uint)right ? 1 : 0); break;
            case WasmOpcodes.I32GreaterThanUnsigned: Narrow(static (left, right) => (uint)left > (uint)right ? 1 : 0); break;
            case WasmOpcodes.I32GreaterThanOrEqualUnsigned: Narrow(static (left, right) => (uint)left >= (uint)right ? 1 : 0); break;
            case WasmOpcodes.I32Add: Narrow(static (left, right) => left + right); break;
            case WasmOpcodes.I32Subtract: Narrow(static (left, right) => left - right); break;
            case WasmOpcodes.I32Multiply: Narrow(static (left, right) => left * right); break;
            case WasmOpcodes.I32And: Narrow(static (left, right) => left & right); break;
            case WasmOpcodes.I32Or: Narrow(static (left, right) => left | right); break;
            case WasmOpcodes.I32Xor: Narrow(static (left, right) => left ^ right); break;
            case WasmOpcodes.I64Equal: Compare(static (left, right) => left == right); break;
            case WasmOpcodes.I64GreaterThanUnsigned: Compare(static (left, right) => (ulong)left > (ulong)right); break;
            case WasmOpcodes.I64GreaterThanOrEqualUnsigned: Compare(static (left, right) => (ulong)left >= (ulong)right); break;
            case WasmOpcodes.I64Add: Wide(static (left, right) => left + right); break;
            case WasmOpcodes.I64Subtract: Wide(static (left, right) => left - right); break;
            case WasmOpcodes.I64Multiply: Wide(static (left, right) => left * right); break;
            case WasmOpcodes.I64ShiftRightUnsigned: Wide(static (left, right) => left >>> (int)right); break;
            case WasmOpcodes.F32Equal:
                Narrow(static (left, right) => BitConverter.Int32BitsToSingle(left) == BitConverter.Int32BitsToSingle(right) ? 1 : 0);
                break;
            case WasmOpcodes.F64Equal:
                Compare(static (left, right) => BitConverter.Int64BitsToDouble(left) == BitConverter.Int64BitsToDouble(right));
                break;
            case WasmOpcodes.I32WrapI64 or WasmOpcodes.I64ExtendI32Unsigned: PushI32(PopI32()); break;
            case WasmOpcodes.I32ReinterpretF32 or WasmOpcodes.I64ReinterpretF64: break;
            case WasmOpcodes.Prefixed: Bulk(operand.Alignment); break;
            case WasmOpcodes.SimdPrefixed: Vector(operand); break;
            default: throw new InvalidOperationException($"Unexpected opcode 0x{instruction.Opcode:x2}.");
        }
    }

    private void Bulk(uint operation)
    {
        var count = PopI32();
        var from = PopI32();
        var to = Memory.AsSpan(PopI32(), count);
        if (operation == WasmOpcodes.MemoryFill) to.Fill((byte)from);
        else if (operation == WasmOpcodes.MemoryCopy) Memory.AsSpan(from, count).CopyTo(to);
        else throw new InvalidOperationException($"Unexpected bulk memory operation {operation}.");
    }

    private void Vector(WasmInstructionOperand operand)
    {
        var operation = operand.Shape == WasmInstructionOperandShape.PrefixedUnsignedLeb128
            ? operand.UnsignedValue
            : operand.Alignment;
        switch (operation)
        {
            case WasmSimdOpcodes.V128Load: Load(operand.Third, 16); break;
            case WasmSimdOpcodes.V128Store: Store(operand.Third, 16); break;
            case WasmSimdOpcodes.I8x16Splat: Splat(1); break;
            case WasmSimdOpcodes.I16x8Splat: Splat(2); break;
            case WasmSimdOpcodes.I32x4Splat or WasmSimdOpcodes.F32x4Splat: Splat(4); break;
            case WasmSimdOpcodes.I64x2Splat or WasmSimdOpcodes.F64x2Splat: Splat(8); break;
            case WasmSimdOpcodes.I32x4ExtractLane: Assert.Equal(0u, operand.Offset); PushI32(PopI32()); break;
            case WasmSimdOpcodes.I64x2ExtractLane: Assert.Equal(0u, operand.Offset); Stack.Push((ulong)Stack.Pop()); break;
            default: throw new InvalidOperationException($"Unexpected vector operation {operation}.");
        }
    }

    private void Splat(int width)
    {
        var lane = Stack.Pop() & ((UInt128.One << (width * 8)) - 1);
        var vector = UInt128.Zero;
        for (var bits = 0; bits < 128; bits += width * 8) vector |= lane << bits;
        Stack.Push(vector);
    }

    private void Load(uint offset, int width)
    {
        var bytes = Memory.AsSpan(PopI32() + (int)offset, width);
        var value = UInt128.Zero;
        for (var index = width - 1; index >= 0; index--) value = value << 8 | bytes[index];
        Stack.Push(value);
    }

    private void Store(uint offset, int width)
    {
        var value = Stack.Pop();
        var bytes = Memory.AsSpan(PopI32() + (int)offset, width);
        for (var index = 0; index < width; index++, value >>= 8) bytes[index] = (byte)(value & 0xff);
    }

    private void Narrow(Func<int, int, int> operation)
    {
        var right = PopI32();
        PushI32(operation(PopI32(), right));
    }

    private void Compare(Func<long, long, bool> operation)
    {
        var right = PopI64();
        PushI32(operation(PopI64(), right) ? 1 : 0);
    }

    private void Wide(Func<long, long, long> operation)
    {
        var right = PopI64();
        Stack.Push(unchecked((ulong)operation(PopI64(), right)));
    }
}
