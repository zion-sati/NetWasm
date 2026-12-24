// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions;

// Instructions, bodies and what a run is read against.
internal static class ExpressionFixtures
{
    public static readonly AssemblyIdentity Assembly = new("InvariantExpressionUnitTests");
    public static readonly CliTypeIdentity Integer = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity Real = CliTypeIdentity.Primitive("f8", CliValueKind.F8);

    public static CilInstruction I(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    public static CilInstruction I(CilOperation operation, int operand) => new(0, 1, operation,
        operation == CilOperation.LoadInt32 ? new CilOperand.ConstantI4(operand) : new CilOperand.Index(operand));

    public static CilInstruction Jump(CilOperation operation, int offset) => new(0, 1, operation, new CilOperand.BranchTarget(offset));

    public static CilInstruction Call(MethodInstanceModel method) => new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(method));

    public static ImmutableArray<CilInstruction> Numbered(params CilInstruction[] code) =>
        [.. code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })];

    // Locals i4, i8, f4, f8, v128 and a reference; arguments i4, f8 and a reference.
    public static CilMethodBody Body(ImmutableArray<CilInstruction> code, bool instance = false)
    {
        var reference = CliTypeIdentity.ManagedByReference(Integer);
        var signature = new MethodSignatureModel(Integer, [Integer, Real, reference]);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000010), new(Assembly, 0x02000001), "Run", !instance, signature, 1);
        return new(method, 4,
            [CliValueKind.I4, CliValueKind.I8, CliValueKind.F4, CliValueKind.F8, CliValueKind.V128, CliValueKind.ManagedAddress], code);
    }

    public static InvariantExpressionScope Scope(
        CilMethodBody body,
        int[]? targets = null,
        (bool Argument, int Index)[]? written = null,
        Dictionary<int, List<int>>? sources = null,
        int[]? boundaries = null) =>
        new(body, targets ?? [.. Enumerable.Repeat(-1, body.Instructions.Length)], [.. written ?? []],
            Landings.Of(sources ?? [], body.Instructions.Length), [.. boundaries ?? []],
            LocalAccesses.Of(body.Instructions, body.Locals.Length));

    public static MethodInstanceModel Method(
        string type, string name, CliTypeIdentity returns, CliTypeIdentity[] parameters, CliTypeIdentity[]? arguments = null,
        bool isStatic = true, CliTypeIdentity[]? typeArguments = null)
    {
        var signature = new MethodSignatureModel(returns, [.. parameters]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000020), new(Assembly, 0x02000002), name, isStatic, signature, 1);
        var declaring = CliTypeIdentity.Named(Assembly, "System", type, isValueType: false);
        if (typeArguments is not null) declaring = CliTypeIdentity.GenericInstantiation(declaring, [.. typeArguments]);
        return new(definition, declaring, [.. arguments ?? []], signature);
    }
}
