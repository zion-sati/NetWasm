// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.StructParameters;

using static ConstantRewriteTestSupport;

public sealed class DefaultStructReaderTests
{
    private static readonly CliTypeIdentity Struct = CliTypeIdentity.Named(new AssemblyIdentity("Program"), "Program", "Format", isValueType: true);

    [Fact]
    public void ALocalInitializedAndLoadedIsAStructsDefault() =>
        Assert.True(Pushes(Loaded(Struct, cleared: 1, loaded: 1), 3));

    [Theory]
    [InlineData("another local")]
    [InlineData("a primitive")]
    [InlineData("a reference")]
    [InlineData("not cleared")]
    [InlineData("a cleared element")]
    public void AnythingElseIsNot(string shape)
    {
        var instructions = shape switch
        {
            "another local" => Loaded(Struct, cleared: 2, loaded: 1),
            "a primitive" => Loaded(CliTypeIdentity.Primitive("i4", CliValueKind.I4), cleared: 1, loaded: 1),
            "a reference" => Loaded(CliTypeIdentity.Named(new AssemblyIdentity("Program"), "Program", "Class", isValueType: false), cleared: 1, loaded: 1),
            "not cleared" => Loaded(Struct, cleared: 1, loaded: 1).SetItem(1, Instruction(1, CilOperation.Pop)),
            _ => Loaded(Struct, cleared: 1, loaded: 1).SetItem(0, Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1))),
        };

        Assert.False(Pushes(instructions, 3));
    }

    [Fact]
    public void ALoadWithNothingBeforeItOrAnotherInstructionIsNot()
    {
        Assert.False(Pushes([Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0))], 0));
        Assert.False(Pushes([Instruction(0, CilOperation.LoadNull)], 0));
    }

    [Fact]
    public void AStructPutTogetherFromZerosIsItsDefault() =>
        Assert.True(Assembled([Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(0, CilOperation.LoadInt64, new CilOperand.ConstantI8(0)), Instruction(0, CilOperation.LoadNull)]));

    [Fact]
    public void AStructGivenAnotherValueIsNot()
    {
        CilInstruction[] others = [Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(71)),
            Instruction(0, CilOperation.LoadInt64, new CilOperand.ConstantI8(1)), Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(3))];

        Assert.All(others, static other => Assert.False(Assembled([other, Instruction(0, CilOperation.LoadNull)])));
        Assert.All(others, static other => Assert.False(Assembled([Instruction(0, CilOperation.LoadNull), other])));
    }

    // A field of another local, and a store whose value and address the block does not hold, tell nothing.
    [Fact]
    public void AStoreToAnotherLocalOrWithoutItsOperandsIsNot()
    {
        Assert.False(Assembled([Instruction(0, CilOperation.LoadNull)], stored: 2));
        Assert.False(Pushes([Instruction(0, CilOperation.StoreField), Instruction(1, CilOperation.LoadLocal, new CilOperand.Index(1))], 1));
        Assert.False(Pushes([Instruction(0, CilOperation.LoadNull), Instruction(1, CilOperation.StoreField),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(1))], 2));
        Assert.False(Pushes([Instruction(0, CilOperation.InitializeObject, new CilOperand.TypeIdentity(Struct)),
            Instruction(1, CilOperation.LoadLocal, new CilOperand.Index(1))], 1));
    }

    // Scalar replacement gives a field the local its value was stored to.
    [Theory]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    [InlineData(7, false)]
    public void AFieldGivenALocalThatHoldsZeroIsAsDefault(int local, bool isDefault) =>
        Assert.Equal(isDefault, Assembled([Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(local))]));

    [Fact]
    public void NeedsWhatTheLocalsHold() =>
        Assert.Throws<ArgumentNullException>(() => new DefaultStructReader().Pushes([Instruction(0, CilOperation.LoadNull)], 0, null!));

    private static bool Pushes(ImmutableArray<CilInstruction> block, int position) => new DefaultStructReader().Pushes(block, position,
        new Dictionary<int, ScalarConstant>
        {
            [4] = new ScalarConstant.Null(),
            [5] = new ScalarConstant.Int32(0),
            [6] = new ScalarConstant.Int32(7),
        });

    // ldloca.1; initobj; (ldloca; value; stfld)*; ldloc.1
    private static bool Assembled(CilInstruction[] values, int stored = 1)
    {
        var instructions = new List<CilInstruction>
        {
            Instruction(0, CilOperation.LoadLocalAddress, new CilOperand.Index(1)),
            Instruction(1, CilOperation.InitializeObject, new CilOperand.TypeIdentity(Struct)),
        };
        foreach (var value in values)
        {
            instructions.Add(Instruction(0, CilOperation.LoadLocalAddress, new CilOperand.Index(stored)));
            instructions.Add(value);
            instructions.Add(Instruction(0, CilOperation.StoreField));
        }
        instructions.Add(Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(1)));
        return Pushes([.. instructions], instructions.Count - 1);
    }

    // ldloca; initobj; nop; ldloc
    private static ImmutableArray<CilInstruction> Loaded(CliTypeIdentity type, int cleared, int loaded) =>
    [
        Instruction(0, CilOperation.LoadLocalAddress, new CilOperand.Index(cleared)),
        Instruction(1, CilOperation.InitializeObject, new CilOperand.TypeIdentity(type)),
        Instruction(2, CilOperation.Nop),
        Instruction(3, CilOperation.LoadLocal, new CilOperand.Index(loaded)),
    ];
}
