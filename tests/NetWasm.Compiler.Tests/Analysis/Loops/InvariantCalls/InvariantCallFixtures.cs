// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

internal static class InvariantCallFixtures
{
    public static readonly AssemblyIdentity Assembly = new("fixture");
    public static readonly CliTypeIdentity Float64 = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    public static readonly CliTypeIdentity Float32 = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    public static readonly MethodInstanceModel Sqrt = Method("Sqrt", Float64);
    public static readonly MethodInstanceModel SqrtF = Method("SqrtF", Float32);
    public static readonly MethodInstanceModel Pow = Method("Pow", Float64, parameters: 2);

    public static CilInstruction I(CilOperation operation, CilOperand? operand = null) =>
        new(0, 0, operation, operand ?? new CilOperand.None());

    public static CilInstruction I(CilOperation operation, int value) => I(operation, new CilOperand.ConstantI4(value));

    public static CilInstruction F4(float value) => I(CilOperation.LoadFloat32, new CilOperand.ConstantF4(value));

    public static CilInstruction Arg(int index) => I(CilOperation.LoadArgument, new CilOperand.Index(index));

    public static CilInstruction Local(int index) => I(CilOperation.LoadLocal, new CilOperand.Index(index));

    public static CilInstruction Call(MethodInstanceModel method) => I(CilOperation.Call, new CilOperand.MethodInstance(method));

    public static CilInstruction Target(CilOperation operation, int offset) => I(operation, new CilOperand.BranchTarget(offset));

    public static MethodInstanceModel Method(string name, CliTypeIdentity value, int parameters = 1)
    {
        var signature = MethodSignatureModel.Create(value, [.. Enumerable.Repeat(value, parameters)]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), name, true, signature, 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "Fixture", "Calls", isValueType: false), [], signature);
    }

    // The instructions, each at the offset of its index, in a method taking two doubles with an int and a double local.
    public static CilMethodBody Body(CilInstruction[] code, bool isStatic = true)
    {
        var instructions = code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 }).ToImmutableArray();
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), Float64, Float64);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", isStatic, signature, 1);
        return new(method, 4, [CliValueKind.I4, CliValueKind.F8], instructions)
        {
            LocalSignatureTypes = [CliTypeIdentity.Primitive("i4", CliValueKind.I4), Float64],
        };
    }

    public static CallHoistingState State(CilInstruction[] code, int[]? landed = null, bool isStatic = true)
    {
        var body = Body(code, isStatic);
        return new(body, landed ?? new int[body.Instructions.Length + 1], new AddressTakenVariableFinder().Find(body.Instructions));
    }

    // i = 0; goto test; start: body; pop; i = i + 1; test: if (i < 10) goto start; return.
    public static CilMethodBody Loop(CilInstruction[] body)
    {
        var code = new List<CilInstruction>();
        code.AddRange([I(CilOperation.LoadInt32, 0), I(CilOperation.StoreLocal, new CilOperand.Index(0))]);
        var jump = code.Count;
        code.Add(I(CilOperation.Branch));
        var start = code.Count;
        code.AddRange(body);
        code.Add(I(CilOperation.Pop));
        code.AddRange([Local(0), I(CilOperation.LoadInt32, 1), I(CilOperation.Add), I(CilOperation.StoreLocal, new CilOperand.Index(0))]);
        var test = code.Count;
        code.AddRange([Local(0), I(CilOperation.LoadInt32, 10), Target(CilOperation.BranchIfLessThanSigned, start)]);
        code.Add(I(CilOperation.Return));
        code[jump] = Target(CilOperation.Branch, test);
        return Body([.. code]);
    }
}

internal sealed class OperandCalledMethods : ICalledMethodResolver
{
    public int Asked { get; private set; }

    public MethodInstanceModel? Resolve(CilInstruction instruction)
    {
        Asked++;
        return instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }
}

internal sealed class PureMethods(params MethodInstanceModel[] pure) : IPureMathCallClassifier
{
    public bool IsPure(MethodInstanceModel method) => pure.Contains(method);
}
