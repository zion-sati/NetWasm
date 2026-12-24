// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The method bodies the local slot sharing actors' tests share.
internal static class SlotSharingFixtures
{
    public static readonly AssemblyIdentity Assembly = new("fixture");
    public static readonly CliTypeIdentity IntType = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity BoolType = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    public static readonly CliTypeIdentity ObjectType = CliTypeIdentity.Named(Assembly, "System", "Object", isValueType: false);

    public static bool IsLocal(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress;

    public static int Local(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;

    public static CilMethodBody Body(ImmutableArray<CliTypeIdentity> locals, ImmutableArray<CilInstruction> code)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new EntityKey(Assembly, 0x02000001), "Run", true,
            new MethodSignatureModel(IntType, [IntType]), 1);
        return new(method, 4, [.. locals.Select(local => local.StackKind)], code) { LocalSignatureTypes = locals };
    }
}
