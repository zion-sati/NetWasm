// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

// The loops the idiom actors read, as CIL. A fill loop's entry jump is at 2, its body at 3, its increment at 7 and its
// test at 11; a copy loop's increment is at 9 and its test at 13.
internal static class ArrayIdiomFixtures
{
    public const int FillJump = 2;
    public const int FillStore = 6;
    public const int FillCondition = 11;
    public const int FillBranch = 13;
    public const int CopyStore = 8;
    public const int CopyCondition = 13;

    public static readonly AssemblyIdentity Assembly = new("fixture");
    public static readonly CliTypeIdentity I4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity I8 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    public static readonly CliTypeIdentity R4 = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    public static readonly CliTypeIdentity R8 = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    public static readonly CliTypeIdentity U1 = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    public static readonly CliTypeIdentity Reference =
        CliTypeIdentity.Named(Assembly, "Fixture", "Item", isValueType: false);
    // A value type of the int stack kind whose element size the rewrite does not know, such as an enum.
    public static readonly CliTypeIdentity EnumLike =
        CliTypeIdentity.Named(Assembly, "Fixture", "Kind", isValueType: true, CliValueKind.I4);

    public static CilInstruction At(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    public static CilInstruction Local(CilOperation operation, int local, int offset = 0) =>
        At(offset, operation, new CilOperand.Index(local));

    public static CilInstruction Constant(int value, int offset = 0) =>
        At(offset, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    public static CilInstruction Target(CilOperation operation, int target, int offset = 0) =>
        At(offset, operation, new CilOperand.BranchTarget(target));

    // Each instruction at its index.
    public static ImmutableArray<CilInstruction> Numbered(params CilInstruction[] instructions) =>
        [.. instructions.Select((instruction, index) => At(index, instruction.Operation, instruction.Operand))];

    // for (counter0 = 0; counter0 < 10; counter0++) local1[counter0] = 7;
    public static ImmutableArray<CilInstruction> FillLoop() => new CilBuilder()
        .Loop(0, loop => loop
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 7)
            .Op(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(I4)))
        .Local(CilOperation.LoadLocal, 0).Return().Build();

    // for (counter0 = 0; counter0 < 10; counter0++) local2[counter0] = local1[counter0];
    public static ImmutableArray<CilInstruction> CopyLoop() => new CilBuilder()
        .Loop(0, loop => loop
            .Local(CilOperation.LoadLocal, 2).Local(CilOperation.LoadLocal, 0)
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(I4))
            .Op(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(I4)))
        .Local(CilOperation.LoadLocal, 0).Return().Build();

    // The loop's test as the bound reader gives it for a constant end of 10.
    public static LoopTest TenTest(int branch = FillBranch) => new([Constant(10)], branch);

    public static LoopFacts Facts(params (int Local, int Length)[] lengths) =>
        new(lengths.ToDictionary(entry => entry.Local, entry => entry.Length), new HashSet<int>());

    public static CilMethodBody Body(ImmutableArray<CilInstruction> instructions) =>
        new(new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference), 1),
            3, [CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference], instructions)
        { LocalSignatureTypes = [I4, CliTypeIdentity.SzArray(I4), CliTypeIdentity.SzArray(I4)] };

    // An instruction as what it does and on what, whatever its offset.
    public static (CilOperation Operation, CilOperand Operand) Shape(CilInstruction instruction) =>
        (instruction.Operation, instruction.Operand);

    public static (CilOperation Operation, CilOperand Operand)[] Shapes(IEnumerable<CilInstruction> instructions) =>
        [.. instructions.Select(Shape)];
}
