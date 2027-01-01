// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

// Counted loops with conditions, as the pipeline hands them over: i in local 0 from argument Start up to argument End, over
// the array in argument 0. Statements name their branch targets: Step is the loop's i = i + 1.
internal static class LoopBodies
{
    public const int Step = -1;
    public const int Start = 1;
    public const int End = 2;
    public const int Limit = 3;

    public static readonly CliTypeIdentity I4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity I8 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    public static readonly CliTypeIdentity F4 = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    public static readonly CliTypeIdentity F8 = CliTypeIdentity.Primitive("f8", CliValueKind.F8);

    // body, then result once the loop ends; locals after the counter, each 0 at first.
    public static CilMethodBody Loop(CilInstruction[] body, CilInstruction[] result, params CliTypeIdentity[] locals)
    {
        var code = new List<CilInstruction> { Arg(Start), Store(0), I(CilOperation.Branch) };
        var first = code.Count;
        code.AddRange(body);
        var step = code.Count;
        code.AddRange([Local(0), Int(1), I(CilOperation.Add), Store(0)]);
        code[2] = To(CilOperation.Branch, code.Count);
        code.AddRange([Local(0), Arg(End), To(CilOperation.BranchIfLessThanSigned, first), .. result, I(CilOperation.Return)]);
        for (var index = first; index < step; index++)
        {
            // Targets inside the body count from its start.
            if (code[index].Operand is CilOperand.BranchTarget { Offset: var target })
                code[index] = code[index] with { Operand = new CilOperand.BranchTarget(target == Step ? step : target >= 1000 ? code.Count - 1000 + target : first + target) };
        }
        var assembly = new AssemblyIdentity("fixture");
        return new(new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.I4), 1),
            8, [CliValueKind.I4, .. locals.Select(static local => local.StackKind)],
            [.. code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })])
        {
            LocalSignatureTypes = [I4, .. locals],
        };
    }

    // a[i], or a[i + offset].
    public static CilInstruction[] Item(CliTypeIdentity type, int offset = 0) =>
        [Arg(0), Local(0), .. offset == 0 ? Array.Empty<CilInstruction>() : [Int(offset), I(CilOperation.Add)], new(0, 0, CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(type))];

    // if (a[i] test limit) return i; and -1 after the loop, written as the branch that skips the return.
    public static CilMethodBody Search(CliTypeIdentity type, CilOperation skip) =>
        Loop([.. Item(type), Arg(Limit), To(skip, Step), Local(0), I(CilOperation.Return)], [Int(-1)]);

    // Matching elements of an int array, x > limit, run statements, and the loop returns local 1.
    public static CilMethodBody Fold(CilInstruction[] statements, params CliTypeIdentity[] locals) =>
        Loop([.. Item(I4), Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), .. statements], [Local(1)], locals);

    // x = x op value, checked additions included.
    public static CilInstruction[] Folds(int local, CilInstruction[] value, params CilOperation[] operations) =>
        [Local(local), .. value, .. operations.Select(static operation => I(operation)), Store(local)];

    public static CilInstruction I(CilOperation operation) => new(0, 0, operation, new CilOperand.None());

    public static CilInstruction Int(int value) => new(0, 0, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    public static CilInstruction Long(long value) => new(0, 0, CilOperation.LoadInt64, new CilOperand.ConstantI8(value));

    public static CilInstruction Arg(int index) => new(0, 0, CilOperation.LoadArgument, new CilOperand.Index(index));

    public static CilInstruction Local(int index) => new(0, 0, CilOperation.LoadLocal, new CilOperand.Index(index));

    public static CilInstruction Store(int index) => new(0, 0, CilOperation.StoreLocal, new CilOperand.Index(index));

    public static CilInstruction To(CilOperation operation, int target) => new(0, 0, operation, new CilOperand.BranchTarget(target));

    public static ConditionalLoopVectorizer Vectorizer(DesktopCilRunner methods, bool enabled = true, long? limit = null) =>
        ConditionalLoopVectorizerFactory.Create(methods, new NoCalls(), new PureMathCallClassifier(), new FixedLimit(limit), TopTested.ListBodies.Fields, enabled);

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
