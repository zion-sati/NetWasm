// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;
using NetWasm.Compiler.Metadata.PlatformGuards;

namespace NetWasm.Compiler.Metadata.Tests.PlatformGuards;

public sealed class GuardBranchProverTests
{
    // The call whose result is false, then the given instructions, one byte each, with a target's offset by index.
    private static ImmutableArray<RawCilInstruction> Code(params (OpCode Code, int[] Targets)[] instructions) =>
    [
        new(0, OpCodes.Call, null),
        .. instructions.Select(static (instruction, index) =>
            new RawCilInstruction(index + 1, instruction.Code, null) { BranchTargets = [.. instruction.Targets] }),
    ];

    private static (OpCode, int[]) Op(OpCode code, params int[] targets) => (code, targets);

    // Each instruction is entered from the one before it, unless the test says otherwise.
    private static Dictionary<int, int> Prove(ImmutableArray<RawCilInstruction> raw, byte[]? bytes = null,
        Dictionary<int, HashSet<int>>? predecessors = null)
    {
        predecessors ??= raw.Skip(1).ToDictionary(static instruction => instruction.Offset,
            instruction => new HashSet<int> { raw[raw.IndexOf(instruction) - 1].Offset });
        var branches = new Dictionary<int, int>();
        new GuardBranchProver().Prove(raw, 0, bytes ?? new byte[raw.Length + 2], predecessors, branches);
        return branches;
    }

    [Fact]
    public void ABranchTheFalseValueDecidesGoesItsProvenWay()
    {
        Assert.Equal(2, Prove(Code(Op(OpCodes.Brtrue_S, 3), Op(OpCodes.Ret), Op(OpCodes.Ret)))[1]);
        Assert.Equal(3, Prove(Code(Op(OpCodes.Brfalse_S, 3), Op(OpCodes.Ret), Op(OpCodes.Ret)))[1]);
        Assert.Equal(2, Prove(Code(Op(OpCodes.Brtrue, 3), Op(OpCodes.Ret), Op(OpCodes.Ret)))[1]);
        Assert.Equal(3, Prove(Code(Op(OpCodes.Brfalse, 3), Op(OpCodes.Ret), Op(OpCodes.Ret)))[1]);
    }

    // Negation, a no-op, locals and an unconditional branch carry the value on.
    [Fact]
    public void TheValueIsFollowedThroughTestsLocalsAndBranches()
    {
        var raw = Code(Op(OpCodes.Nop), Op(OpCodes.Ldc_I4_0), Op(OpCodes.Ceq), Op(OpCodes.Stloc_1), Op(OpCodes.Ldc_I4_1),
            Op(OpCodes.Stloc_0), Op(OpCodes.Ldloc_1), Op(OpCodes.Br_S, 9), Op(OpCodes.Brtrue_S, 11), Op(OpCodes.Ret),
            Op(OpCodes.Ret));
        var predecessors = raw.Skip(1).ToDictionary(static instruction => instruction.Offset,
            static instruction => new HashSet<int> { instruction.Offset - 1 });

        Assert.Equal(11, Prove(raw, predecessors: predecessors)[9]);
        Assert.Equal(6, Prove(Code(Op(OpCodes.Br, 2), Op(OpCodes.Ldc_I4_1), Op(OpCodes.Ceq), Op(OpCodes.Brfalse_S, 6),
            Op(OpCodes.Ret), Op(OpCodes.Ret)))[4]);
    }

    // Short and long local operands name the same locals.
    [Fact]
    public void ALocalsIndexIsReadFromItsOperand()
    {
        // stloc.s 4 at 1; ldloc 4 at 2 (two bytes of operand after a two byte opcode); brtrue.s at 3.
        var raw = Code(Op(OpCodes.Stloc_S), Op(OpCodes.Ldloc), Op(OpCodes.Brtrue_S, 5), Op(OpCodes.Ret), Op(OpCodes.Ret));
        var bytes = new byte[8];
        bytes[2] = 4;
        bytes[4] = 4;

        Assert.Equal(4, Prove(raw, bytes)[3]);
    }

    public static TheoryData<OpCode[]> Unfollowed => new()
    {
        new[] { OpCodes.Stloc_0, OpCodes.Stloc_0 },
        new[] { OpCodes.Stloc_0, OpCodes.Ldloc_1 },
        new[] { OpCodes.Ceq },
        new[] { OpCodes.Stloc_0, OpCodes.Brtrue_S },
        new[] { OpCodes.Brtrue_S },
        new[] { OpCodes.Pop, OpCodes.Ret },
        new[] { OpCodes.Nop },
    };

    // A store or test with too little on the stack, an unknown local, a branch with nothing after it, the method's end
    // and any other instruction end the proof.
    [Theory]
    [MemberData(nameof(Unfollowed))]
    public void AProofStopsAtWhatItCannotFollow(OpCode[] codes) =>
        Assert.Empty(Prove(Code([.. codes.Select(code => Op(code, 0))])));

    [Fact]
    public void AProofStopsWhereAnotherWayEntersOrNoneDoes()
    {
        var raw = Code(Op(OpCodes.Brtrue_S, 3), Op(OpCodes.Ret), Op(OpCodes.Ret));

        Assert.Empty(Prove(raw, predecessors: new() { [1] = [0, 7] }));
        Assert.Empty(Prove(raw, predecessors: new() { [1] = [7] }));
        Assert.Empty(Prove(raw, predecessors: []));
    }

    [Fact]
    public void AProofStopsAtAnInstructionItHasSeen()
    {
        // br.s back to itself, entered once from the call.
        var raw = Code(Op(OpCodes.Br_S, 1));

        Assert.Empty(Prove(raw, predecessors: new() { [1] = [0] }));
    }
}
