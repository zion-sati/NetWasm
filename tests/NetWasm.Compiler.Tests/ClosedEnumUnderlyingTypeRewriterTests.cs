// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class ClosedEnumUnderlyingTypeRewriterTests
{
    private static readonly AssemblyIdentity Assembly = new("CoreLib");
    private static readonly EntityKey TypeType = new(Assembly, 0x02000002);
    private static readonly EntityKey EnumType = new(Assembly, 0x02000003);
    private static readonly EntityKey OtherType = new(Assembly, 0x02000004);
    private static readonly CliTypeIdentity Color = CliTypeIdentity.Named(Assembly, "Fixtures", "Color", true);
    private static readonly CliTypeIdentity Point = CliTypeIdentity.Named(Assembly, "Fixtures", "Point", true);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly MethodDefinitionModel Caller = new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run",
        IsStatic: true, MethodSignatureModel.Create(CliValueKind.Void), 1);

    // typeof(Color).GetEnumUnderlyingType() and Enum.GetUnderlyingType(typeof(Color)) become typeof(byte), for Color
    // alone or nested in a closed generic type.
    [Theory]
    [InlineData(false, CilOperation.CallVirtual, false)]
    [InlineData(false, CilOperation.Call, false)]
    [InlineData(true, CilOperation.Call, false)]
    [InlineData(false, CilOperation.CallVirtual, true)]
    public void AClosedEnumsUnderlyingTypeIsItsTypeToken(bool viaEnum, CilOperation call, bool nested)
    {
        var body = Body(nested ? CliTypeIdentity.GenericInstantiation(Color, [Byte]) : Color, call);

        var rewritten = Rewriter(viaEnum ? EnumGetUnderlyingType() : TypeGetEnumUnderlyingType()).Rewrite(body);

        Assert.Equal(Byte, Assert.IsType<CilOperand.TypeIdentity>(rewritten.Instructions[0].Operand).Value);
        Assert.Equal(CilOperation.LoadTypeToken, rewritten.Instructions[0].Operation);
        Assert.Equal(CilOperation.MaterializeType, rewritten.Instructions[1].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[2].Operation);
        Assert.IsType<CilOperand.None>(rewritten.Instructions[2].Operand);
        Assert.Equal(body.Instructions.Select(static instruction => instruction.Offset),
            rewritten.Instructions.Select(static instruction => instruction.Offset));
    }

    // A type that is no enum keeps the call, which throws; so do an open type, a type with no definition, another
    // method, a call a branch reaches, and a token that does not feed the call.
    [Theory]
    [InlineData("not an enum")]
    [InlineData("open")]
    [InlineData("array")]
    [InlineData("other method")]
    [InlineData("other owner")]
    [InlineData("instance Enum method")]
    [InlineData("unresolved")]
    [InlineData("branch to the call")]
    [InlineData("branch to the materialization")]
    [InlineData("no materialization")]
    [InlineData("no call")]
    [InlineData("no token")]
    public void OtherShapesKeepTheirCall(string shape)
    {
        var type = shape switch
        {
            "not an enum" => Point,
            "open" => CliTypeIdentity.GenericInstantiation(Color, [CliTypeIdentity.GenericParameter(false, 0)]),
            "array" => CliTypeIdentity.SzArray(Color),
            _ => Color,
        };
        ImmutableArray<CilInstruction> instructions =
        [
            new(0, 1, shape == "no token" ? CilOperation.LoadNull : CilOperation.LoadTypeToken,
                shape == "no token" ? new CilOperand.None() : new CilOperand.TypeIdentity(type)),
            new(1, 2, shape == "no materialization" ? CilOperation.Nop : CilOperation.MaterializeType, new CilOperand.None()),
            new(2, 3, shape == "no call" ? CilOperation.Pop : CilOperation.CallVirtual, new CilOperand.None()),
            new(3, 4, CilOperation.Branch, new CilOperand.BranchTarget(shape switch
            {
                "branch to the call" => 2,
                "branch to the materialization" => 1,
                _ => 0,
            })),
        ];
        var method = shape switch
        {
            "other method" => TypeGetEnumUnderlyingType() with
            {
                Definition = TypeGetEnumUnderlyingType().Definition with { Name = "GetElementType" },
            },
            "other owner" => TypeGetEnumUnderlyingType() with
            {
                Definition = TypeGetEnumUnderlyingType().Definition with { DeclaringType = OtherType },
            },
            "instance Enum method" => EnumGetUnderlyingType() with
            {
                Definition = EnumGetUnderlyingType().Definition with { IsStatic = false },
            },
            "unresolved" => null,
            _ => TypeGetEnumUnderlyingType(),
        };
        var body = new CilMethodBody(Caller, 1, [], instructions);

        Assert.Same(body, Rewriter(method).Rewrite(body));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => Rewriter(TypeGetEnumUnderlyingType()).Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new ClosedEnumUnderlyingTypeRewriter(null!, new Symbols(), new Definitions(), new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ClosedEnumUnderlyingTypeRewriter(new FixedMethodResolver(null), null!, new Definitions(), new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ClosedEnumUnderlyingTypeRewriter(new FixedMethodResolver(null), new Symbols(), null!, new BranchTargetFinder()));
    }

    private static ClosedEnumUnderlyingTypeRewriter Rewriter(MethodInstanceModel? method) =>
        new(new FixedMethodResolver(method), new Symbols(), new Definitions(), new BranchTargetFinder());

    private static CilMethodBody Body(CliTypeIdentity type, CilOperation call) => new(Caller, 1, [],
    [
        new(0, 1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type)),
        new(1, 2, CilOperation.MaterializeType, new CilOperand.None()),
        new(2, 3, call, new CilOperand.None()),
        new(3, 4, CilOperation.Pop, new CilOperand.None()),
    ]);

    private static MethodInstanceModel TypeGetEnumUnderlyingType()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference);
        return new(new(new(Assembly, 0x06000002), TypeType, "GetEnumUnderlyingType", IsStatic: false, signature, 1),
            CliTypeIdentity.Named(Assembly, "System", "Type", isValueType: false), [], signature);
    }

    private static MethodInstanceModel EnumGetUnderlyingType()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference, CliValueKind.ManagedReference);
        return new(new(new(Assembly, 0x06000003), EnumType, "GetUnderlyingType", IsStatic: true, signature, 1),
            CliTypeIdentity.Named(Assembly, "System", "Enum", isValueType: false), [], signature);
    }

    private sealed class FixedMethodResolver(MethodInstanceModel? method) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => method;
    }

    // Fixtures.Color is an enum over byte, alone or as a generic instantiation's definition; Fixtures.Point is a struct.
    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            var definition = identity.Shape == CliTypeShape.GenericInstantiation ? identity.ElementType! : identity;
            var isEnum = definition.FullName == "Fixtures.Color";
            return new(new(Assembly, 0x02000010), "Fixtures", definition.FullName ?? "", identity.IsValueType, [], [])
            {
                IsEnum = isEnum,
                EnumUnderlyingType = isEnum ? Byte : CliTypeIdentity.FromStackKind(CliValueKind.ValueType),
            };
        }
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key == TypeType ? "System.Type" : key == EnumType ? "System.Enum" : "Fixtures.Other";

        public string Format(MethodDefinitionModel method) => $"{Format(method.DeclaringType)}::{method.Name}";
    }
}
