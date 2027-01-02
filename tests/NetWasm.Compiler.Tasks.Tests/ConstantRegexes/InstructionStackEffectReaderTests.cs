// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Emit;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class InstructionStackEffectReaderTests
{
    private static readonly MethodCode Code = new(null!, []);

    [Fact]
    public void TheFirstRuleThatKnowsAnInstructionGivesItsEffect()
    {
        var reader = new InstructionStackEffectReader(
            [new Rule(OpCodes.Nop, 1), new Rule(OpCodes.Dup, 2), new Rule(OpCodes.Dup, 3)], new Declared());

        Assert.Equal(1, Read(OpCodes.Nop).Pops);
        Assert.Equal(2, Read(OpCodes.Dup).Pops);
        Assert.Equal(9, Read(OpCodes.Pop).Pops);

        InstructionStackEffect Read(OpCode operation) => reader.Read(Code, new(0, operation, null), new());
    }

    [Fact]
    public void NullActorsAreRejected()
    {
        var operands = new Int32OperandReader();

        Assert.Throws<ArgumentNullException>(() => new InstructionStackEffectReader(null!, new Declared()));
        Assert.Throws<ArgumentNullException>(() => new InstructionStackEffectReader([], null!));
        Assert.Throws<ArgumentNullException>(() => new StringConstantStackEffectRule(null!));
        Assert.Throws<ArgumentNullException>(() => new Int32ConstantStackEffectRule(null!));
        Assert.Throws<ArgumentNullException>(() => new CallStackEffectRule(null!, new CallStackEffectReader()));
        Assert.Throws<ArgumentNullException>(() => new CallStackEffectRule(operands, null!));
        Assert.Throws<ArgumentNullException>(() => new HandlerStackReader().Read(null!));
    }

    private sealed class Rule(OpCode operation, int pops) : IInstructionStackEffectRule
    {
        public InstructionStackEffect? Read(MethodCode code, RawCilInstruction instruction, ConstantStack stack) =>
            instruction.OpCode == operation ? new(pops, []) : null;
    }

    private sealed class Declared : IInstructionStackEffectReader
    {
        public InstructionStackEffect Read(MethodCode code, RawCilInstruction instruction, ConstantStack stack) => new(9, []);
    }
}
