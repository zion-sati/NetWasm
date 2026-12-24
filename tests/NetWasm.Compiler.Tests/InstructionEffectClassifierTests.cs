// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// What each instruction leaves for later code to see. Arithmetic, conversions without overflow checks, comparisons,
// branches and the loads and stores of locals and arguments leave nothing (taking their address does not); a division leaves nothing when its divisor is floating or a constant pushed by an operand
// wholly in its block (an ldc, or an ldc.i4 a conversion widens) that can make it throw neither for zero nor, signed,
// for -1. Pure Math calls, Unsafe.Add and a loop version's marks (InBoundsIndex, NonZeroAddress) leave
// nothing unless they suspend. A static field read is the caller's to judge; anything else, the volatile prefix
// included, is observable.
public sealed class InstructionEffectClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly CliTypeIdentity Math = CliTypeIdentity.Named(CoreLib, "System", "Math", isValueType: false);
    private static readonly MethodDefinitionModel Exp = Method(0x10, "Exp", CliValueKind.F8, CliValueKind.F8);
    private static readonly MethodDefinitionModel Effect = Method(0x11, "Effect", CliValueKind.Void);
    private static readonly MethodDefinitionModel Add = Method(0x12, "Add", CliValueKind.NativeInt, CliValueKind.NativeInt,
        CliValueKind.I4);
    private static readonly MethodDefinitionModel Fill = Method(0x13, "Fill", CliValueKind.Void, CliValueKind.NativeInt,
        CliValueKind.NativeInt, CliValueKind.I4);
    private static readonly MethodDefinitionModel InBounds = Method(0x14, "Of", CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedReference);
    private static readonly MethodDefinitionModel NonZero = Method(0x15, "Of", CliValueKind.ManagedAddress, CliValueKind.ManagedAddress);

    public static TheoryData<string, string> Rows() => new()
    {
        { "add", "None" }, { "local store", "None" }, { "argument store", "None" }, { "argument address", "Observable" },
        { "static field read", "StaticFieldRead" },
        { "field read", "Observable" }, { "volatile prefix", "Observable" },
        { "unchecked conversion", "None" }, { "checked conversion", "Observable" },
        { "double division", "None" }, { "float remainder", "None" },
        { "division by 7", "None" }, { "long division by 3", "None" },
        { "division by 0", "Observable" }, { "division by -1", "Observable" },
        { "unsigned division by -1", "None" }, { "remainder by -1", "Observable" },
        { "unsigned remainder by -1", "None" }, { "division by a local", "Observable" },
        { "division first in its block", "Observable" }, { "long division by a widened 10", "None" },
        { "long division by a widened 0", "Observable" }, { "long division by a widened -1", "Observable" },
        { "unsigned long division by a widened -1", "None" }, { "long division by conv.u8 of -1", "None" },
        { "native division by conv.u of -1", "Observable" }, { "widened divisor entering its block", "Observable" },
        { "pure Math call", "None" },
        { "call with an effect", "Observable" }, { "suspending pure call", "Observable" },
        { "Unsafe.Add call", "None" }, { "index mark", "None" }, { "address mark", "None" }, { "other intrinsic call", "Observable" },
        { "call through an entity", "Observable" },
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public void InstructionHasItsEffect(string row, string expected)
    {
        var (code, top, blockStart) = Row(row);
        var instructions = code.Select(static (operation, index) => operation with { Offset = index, NextOffset = index + 1 })
            .ToImmutableArray();
        var last = instructions.Length - 1;
        var stacks = StackDictionary.From([new(last, [top, top])]);

        Assert.Equal(expected,
            Classifier().Classify(instructions, stacks, last, blockStart).ToString());
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var marks = new VersionMarkReader(new Intrinsics());
        Assert.Throws<ArgumentNullException>(() => new InstructionEffectClassifier(null!, new PureMathCallClassifier(), marks, new IntegerConstantReader()));
        Assert.Throws<ArgumentNullException>(() => new InstructionEffectClassifier(new Intrinsics(), null!, marks, new IntegerConstantReader()));
        Assert.Throws<ArgumentNullException>(() => new InstructionEffectClassifier(new Intrinsics(), new PureMathCallClassifier(), null!, new IntegerConstantReader()));
        Assert.Throws<ArgumentNullException>(() => new InstructionEffectClassifier(new Intrinsics(), new PureMathCallClassifier(), marks, null!));
        Assert.Throws<ArgumentNullException>(() => Classifier()
            .Classify([Op(CilOperation.Nop)], null!, 0, 0));
    }

    private static InstructionEffectClassifier Classifier() =>
        new(new Intrinsics(), new PureMathCallClassifier(), new VersionMarkReader(new Intrinsics()), new IntegerConstantReader());

    // The instructions, the kind of the divided values and where the block starts; the last instruction is classified.
    private static (CilInstruction[] Code, CliValueKind Top, int BlockStart) Row(string row) => row switch
    {
        "add" => ([Op(CilOperation.Add)], CliValueKind.I4, 0),
        "local store" => ([Op(CilOperation.StoreLocal, new CilOperand.Index(1))], CliValueKind.I4, 0),
        "argument store" => ([Op(CilOperation.StoreArgument, new CilOperand.Index(1))], CliValueKind.I4, 0),
        "argument address" => ([Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(1))], CliValueKind.I4, 0),
        "static field read" => ([Op(CilOperation.LoadStaticField, new CilOperand.Entity(new(Assembly, 0x04000001)))],
            CliValueKind.I4, 0),
        "field read" => ([Op(CilOperation.LoadField, new CilOperand.Entity(new(Assembly, 0x04000001)))], CliValueKind.I4, 0),
        "volatile prefix" => ([Op(CilOperation.Volatile)], CliValueKind.I4, 0),
        "unchecked conversion" => ([Op(CilOperation.ConvertNumeric, Conversion(@checked: false))], CliValueKind.F8, 0),
        "checked conversion" => ([Op(CilOperation.ConvertNumeric, Conversion(@checked: true))], CliValueKind.F8, 0),
        "double division" => ([Op(CilOperation.Divide)], CliValueKind.F8, 0),
        "float remainder" => ([Op(CilOperation.Remainder)], CliValueKind.F4, 0),
        "division by 7" => ([Int(7), Op(CilOperation.Divide)], CliValueKind.I4, 0),
        "long division by 3" => ([Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(3)), Op(CilOperation.Divide)],
            CliValueKind.I8, 0),
        "division by 0" => ([Int(0), Op(CilOperation.Divide)], CliValueKind.I4, 0),
        "division by -1" => ([Int(-1), Op(CilOperation.Divide)], CliValueKind.I4, 0),
        "unsigned division by -1" => ([Int(-1), Op(CilOperation.DivideUnsigned)], CliValueKind.I4, 0),
        "remainder by -1" => ([Int(-1), Op(CilOperation.Remainder)], CliValueKind.I4, 0),
        "unsigned remainder by -1" => ([Int(-1), Op(CilOperation.RemainderUnsigned)], CliValueKind.I4, 0),
        "division by a local" => ([Op(CilOperation.LoadLocal, new CilOperand.Index(0)), Op(CilOperation.Divide)],
            CliValueKind.I4, 0),
        "division first in its block" => ([Int(7), Op(CilOperation.Divide)], CliValueKind.I4, 1),
        "long division by a widened 10" => ([Int(10), Op(CilOperation.ConvertInt64), Op(CilOperation.Divide)], CliValueKind.I8, 0),
        "long division by a widened 0" => ([Int(0), Op(CilOperation.ConvertInt64), Op(CilOperation.Divide)], CliValueKind.I8, 0),
        "long division by a widened -1" => ([Int(-1), Op(CilOperation.ConvertInt64), Op(CilOperation.Remainder)], CliValueKind.I8, 0),
        "unsigned long division by a widened -1" => ([Int(-1), Op(CilOperation.ConvertInt64), Op(CilOperation.DivideUnsigned)],
            CliValueKind.I8, 0),
        // conv.u8 zero-extends -1 to 2^32 - 1, which no value divides into an overflow.
        "long division by conv.u8 of -1" => ([Int(-1), Op(CilOperation.ConvertInt64Unsigned), Op(CilOperation.Divide)],
            CliValueKind.I8, 0),
        // Zero-extending -1 to a native width gives a value that depends on the target, so it counts as no constant.
        "native division by conv.u of -1" => ([Int(-1), Op(CilOperation.ConvertNativeUInt), Op(CilOperation.DivideUnsigned)],
            CliValueKind.NativeInt, 0),
        // `x / (long)(c ? 10 : 0)`: the 10 ends the block before, and another path enters this one with 0.
        "widened divisor entering its block" => ([Int(10), Op(CilOperation.ConvertInt64), Op(CilOperation.Divide)], CliValueKind.I8, 1),
        "pure Math call" => ([Call(Exp)], CliValueKind.F8, 0),
        "call with an effect" => ([Call(Effect)], CliValueKind.I4, 0),
        "suspending pure call" => ([Call(Exp) with { Suspends = true }], CliValueKind.F8, 0),
        "Unsafe.Add call" => ([Call(Add)], CliValueKind.NativeInt, 0),
        "index mark" => ([Call(InBounds)], CliValueKind.I4, 0),
        "address mark" => ([Call(NonZero)], CliValueKind.ManagedAddress, 0),
        "other intrinsic call" => ([Call(Fill)], CliValueKind.NativeInt, 0),
        "call through an entity" => ([Op(CilOperation.Call, new CilOperand.Entity(Exp.Key))], CliValueKind.F8, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(row)),
    };

    private static CilInstruction Op(CilOperation operation, CilOperand? operand = null) =>
        new(0, 1, operation, operand ?? new CilOperand.None());

    private static CilInstruction Int(int value) => Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Call(MethodDefinitionModel method) =>
        Op(CilOperation.Call, new CilOperand.MethodInstance(new(method, Math, [], method.Signature)));

    private static CilOperand.NumericConversion Conversion(bool @checked) =>
        new(BitWidth: 32, DestinationUnsigned: false, Checked: @checked, SourceUnsigned: false, Native: false);

    private static MethodDefinitionModel Method(int token, string name, CliValueKind result, params CliValueKind[] parameters) =>
        new(new(Assembly, 0x06000000 + token), Owner, name, true, MethodSignatureModel.Create(result, parameters), 1);

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method == Add.Key ? RuntimeIntrinsic.UnsafeAdd
                : method == InBounds.Key ? RuntimeIntrinsic.InBoundsIndex
                : method == NonZero.Key ? RuntimeIntrinsic.NonZeroAddress
                : RuntimeIntrinsic.NativeMemoryFill;
            return method == Add.Key || method == Fill.Key || method == InBounds.Key || method == NonZero.Key;
        }
    }
}
