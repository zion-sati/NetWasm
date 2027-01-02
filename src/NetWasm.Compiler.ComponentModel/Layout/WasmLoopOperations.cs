// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

// The instructions known to write memory only as a scalar store does, by a list of what they are: whatever is not in it,
// a call, a bulk or atomic operation, a vector store or anything newer, may write any byte.
internal static class WasmLoopOperations
{
    private const byte Unreachable = 0x00;
    private const byte Nop = 0x01;
    private const byte Block = 0x02;
    private const byte If = 0x04;
    private const byte Else = 0x05;
    private const byte End = 0x0B;
    private const byte Branch = 0x0C;
    private const byte BranchIf = 0x0D;
    private const byte Return = 0x0F;
    private const byte SaturatingPrefix = 0xFC;
    private const byte VectorPrefix = 0xFD;
    private const uint LastSaturatingTruncation = 7;
    private const uint VectorStore = 11;
    private const uint FirstVectorLaneStore = 88;
    private const uint LastVectorLaneStore = 91;
    private const uint LastVectorOperation = 0x113;

    // Anywhere in a loop.
    public static bool Contains(byte[] coreModule, WasmBodyInstruction instruction) =>
        instruction.Opcode is Else or End or Unreachable or >= Branch and <= Return || RunsOn(coreModule, instruction);

    // In code each instruction of which runs only when the one before it did: a block, an if's first arm and a branch not
    // taken lead on, but where a block ends control may come from a branch.
    public static bool RunsOn(byte[] coreModule, WasmBodyInstruction instruction) => instruction.Opcode switch
    {
        Nop or Block or If or BranchIf => true,
        // One the decoder does not read, as it names its memory, could write a place unseen.
        >= WasmMemoryAccessDecoder.FirstLoad and <= WasmMemoryAccessDecoder.LastStore =>
            WasmMemoryAccessDecoder.Decode(coreModule, instruction) is not null,
        SaturatingPrefix => Operation(coreModule, instruction) <= LastSaturatingTruncation,
        VectorPrefix => Operation(coreModule, instruction) is <= LastVectorOperation and not VectorStore
            and not (>= FirstVectorLaneStore and <= LastVectorLaneStore),
        var opcode => WasmStraightLineEffects.TryGet(opcode, out _, out _),
    };

    private static uint Operation(byte[] coreModule, WasmBodyInstruction instruction)
    {
        var at = instruction.Offset + 1;
        return WasmMergeRead.Unsigned(coreModule, ref at);
    }
}
