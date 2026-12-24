// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// A caller that loads a type token, materializes the type and calls a getter on it; the System.Type getter; and the
// definitions of the fixture types (Fixtures.Color an enum, Fixtures.Ref a ref struct, Fixtures.Pair`1 generic).
internal static class ClosedTypeShapes
{
    public static readonly AssemblyIdentity Assembly = new("CoreLib");
    public static readonly EntityKey CallerType = Key(0x02000001);
    public static readonly EntityKey TypeType = Key(0x02000002);
    public static readonly EntityKey OtherType = Key(0x02000003);
    public static readonly MethodDefinitionModel Caller = new(
        Key(0x06000001),
        CallerType,
        "Run",
        IsStatic: true,
        MethodSignatureModel.Create(CliValueKind.Void),
        1);

    public static EntityKey Key(int token) => new(Assembly, token);

    public static CilMethodBody Body(CliTypeIdentity type, CilOperation callOperation = CilOperation.Call) =>
        Body(
        [
            new(0, 1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type)),
            new(1, 2, CilOperation.MaterializeType, new CilOperand.None()),
            new(2, 3, callOperation, new CilOperand.None()),
        ]);

    public static CilMethodBody Body(ImmutableArray<CilInstruction> instructions) =>
        new(Caller, 1, [], instructions);

    public static CliTypeIdentity Type(bool isValueType) => CliTypeIdentity.Named(
        Assembly,
        "Fixtures",
        isValueType ? "Value" : "Reference",
        isValueType);

    public static MethodInstanceModel Getter(string property = "get_IsValueType")
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = new MethodDefinitionModel(
            Key(0x06000002),
            TypeType,
            property,
            IsStatic: false,
            signature,
            1);
        return new(
            definition,
            CliTypeIdentity.Named(Assembly, "System", "Type", isValueType: false),
            [],
            signature);
    }
}

internal sealed class ClosedTypeFixedMethods(MethodInstanceModel? method) : ICalledMethodResolver
{
    public MethodInstanceModel? Resolve(CilInstruction instruction) => method;
}

// Fixtures.Color is an enum and Fixtures.Ref a ref struct, alone or as a generic instantiation's definition.
internal sealed class ClosedTypeDefinitions : ITypeDefinitionResolver
{
    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
    {
        var definition = identity.Shape == CliTypeShape.GenericInstantiation ? identity.ElementType! : identity;
        return new(ClosedTypeShapes.Key(0x02000010), "Fixtures", definition.FullName ?? "", identity.IsValueType, [], [])
        {
            IsEnum = definition.FullName == "Fixtures.Color",
            IsByRefLike = definition.FullName == "Fixtures.Ref",
            GenericArity = definition.FullName == "Fixtures.Pair`1" ? 1 : 0,
        };
    }
}

internal sealed class ClosedTypeSymbols : ISymbolFormatter
{
    public string Format(EntityKey key) => key == ClosedTypeShapes.TypeType
        ? "System.Type"
        : key == ClosedTypeShapes.OtherType
            ? "Fixtures.Other"
            : "Fixtures.Caller";

    public string Format(MethodDefinitionModel method) =>
        $"{Format(method.DeclaringType)}::{method.Name}";
}
