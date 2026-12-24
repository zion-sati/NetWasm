// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

// The types, methods and instructions the ordinal literal tests share.
internal static class OrdinalLiteralFixtures
{
    public static readonly AssemblyIdentity FrameworkAssembly = new("NetWasm.CoreLib");
    public static readonly CliTypeIdentity StringType = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity BoolType = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    public static readonly CliTypeIdentity IntType = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity ComparisonType = CliTypeIdentity.Named(FrameworkAssembly, "System", "StringComparison", true);
    public static readonly CliTypeIdentity OtherType = CliTypeIdentity.Named(FrameworkAssembly, "System", "Other", false);

    // A method of the declaring type (string unless given) returning bool unless given.
    public static MethodInstanceModel Method(
        string name, bool isStatic, CliTypeIdentity[] parameters, CliTypeIdentity? returns = null, CliTypeIdentity? declaring = null)
    {
        var signature = new MethodSignatureModel(returns ?? BoolType, [.. parameters]);
        return new(new MethodDefinitionModel(new EntityKey(FrameworkAssembly, 0x06000100), new EntityKey(FrameworkAssembly, 0x02000100), name, isStatic,
            signature, 0), declaring ?? StringType, [], signature);
    }

    public static CilInstruction Op(CilOperation operation, CilOperand? operand = null) =>
        new(0, 0, operation, operand ?? new CilOperand.None());

    public static CilInstruction Call(MethodInstanceModel method, bool virtualCall = false) =>
        Op(virtualCall ? CilOperation.CallVirtual : CilOperation.Call, new CilOperand.MethodInstance(method));

    public static CilInstruction Argument() => Op(CilOperation.LoadArgument, new CilOperand.Index(0));

    public static CilInstruction Literal(string value) => Op(CilOperation.LoadString, new CilOperand.UserString(value));

    public static CilInstruction Int32(int value) => Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    public static ImmutableArray<CilInstruction> Instructions(params CilInstruction[] instructions) =>
        [.. instructions.Select((instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })];

    // The instructions then a return, each at the offset of its index.
    public static CilMethodBody Body(params CilInstruction[] instructions)
    {
        var method = new MethodDefinitionModel(new(FrameworkAssembly, 0x06000010), new(FrameworkAssembly, 0x02000010), "Run", true,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference), 1);
        return new CilMethodBody(method, 8, [CliValueKind.ManagedReference], Instructions([.. instructions, Op(CilOperation.Return)]));
    }
}
