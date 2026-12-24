// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.GenericCycles;

internal static class CycleFixtures
{
    public static readonly AssemblyIdentity Assembly = new("cycles");
    public static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity Long = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    public static readonly CliTypeIdentity Fault = Named("System", "Exception");

    public static CliTypeIdentity Named(string space, string name) => CliTypeIdentity.Named(Assembly, space, name, false);

    public static CliTypeIdentity Box(CliTypeIdentity argument) =>
        CliTypeIdentity.GenericInstantiation(Named("Fixtures", "Box`1"), [argument]);

    public static CliTypeIdentity Pair(CliTypeIdentity first, CliTypeIdentity second) =>
        CliTypeIdentity.GenericInstantiation(Named("Fixtures", "Pair`2"), [first, second]);

    public static MethodSignatureModel Signature => MethodSignatureModel.Create(CliValueKind.Void);

    public static MethodDefinitionModel Definition(int token, string name) =>
        new(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name, false, Signature, 0x2050 + token);

    public static MethodInstanceModel Instance(MethodDefinitionModel definition, CliTypeIdentity declaring,
        params CliTypeIdentity[] arguments) => new(definition, declaring, [.. arguments], Signature);
}
