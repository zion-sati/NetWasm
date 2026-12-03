// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

public sealed class ClosedTypePropertyCallRewriterTests
{
    private static readonly AssemblyIdentity Assembly = new("CoreLib");
    private static readonly EntityKey CallerType = Key(0x02000001);
    private static readonly EntityKey TypeType = Key(0x02000002);
    private static readonly EntityKey OtherType = Key(0x02000003);
    private static readonly MethodDefinitionModel Caller = new(
        Key(0x06000001),
        CallerType,
        "Run",
        IsStatic: true,
        MethodSignatureModel.Create(CliValueKind.Void),
        1);

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void FoldsClosedTypeFacts(bool isValueType, int expected)
    {
        var body = Body(Type(isValueType));

        var rewritten = Rewriter().Rewrite(body);

        Assert.NotSame(body, rewritten);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.IsType<CilOperand.None>(rewritten.Instructions[0].Operand);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[1].Operation);
        Assert.IsType<CilOperand.None>(rewritten.Instructions[1].Operand);
        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[2].Operation);
        Assert.Equal(
            expected,
            Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[2].Operand).Value);
    }

    // A pointer, function pointer or by-reference type holds a value but is no value type, as .NET reports it.
    [Theory]
    [InlineData("pointer")]
    [InlineData("function pointer")]
    [InlineData("by reference")]
    public void APointerOrByReferenceTypeIsNoValueType(string shape)
    {
        var element = Type(isValueType: true);
        var type = shape switch
        {
            "pointer" => CliTypeIdentity.UnmanagedPointer(element),
            "function pointer" => CliTypeIdentity.FunctionPointer(new CliFunctionPointerSignature(0, 0, 0,
                new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), []))),
            _ => CliTypeIdentity.ManagedByReference(element),
        };

        var rewritten = Rewriter().Rewrite(Body(type));

        Assert.Equal(0, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[2].Operand).Value);
    }

    // Each property's answer for the shapes a closed type can take, as .NET reports them.
    [Theory]
    [InlineData("get_IsEnum", "enum", 1)]
    [InlineData("get_IsEnum", "modified enum", 1)]
    [InlineData("get_IsEnum", "struct", 0)]
    [InlineData("get_IsEnum", "i4", 0)]
    [InlineData("get_IsEnum", "enum array", 0)]
    [InlineData("get_IsGenericType", "generic", 1)]
    [InlineData("get_IsGenericType", "struct", 0)]
    [InlineData("get_IsGenericType", "generic array", 0)]
    [InlineData("get_IsGenericType", "generic definition", 1)]
    [InlineData("get_IsValueType", "generic definition", 1)]
    [InlineData("get_IsEnum", "generic definition", 0)]
    [InlineData("get_IsPrimitive", "i4", 1)]
    [InlineData("get_IsPrimitive", "System.Int32", 1)]
    [InlineData("get_IsPrimitive", "System.Decimal", 0)]
    [InlineData("get_IsPrimitive", "string", 0)]
    [InlineData("get_IsPrimitive", "typedref", 0)]
    [InlineData("get_IsPrimitive", "i4 pointer", 0)]
    [InlineData("get_IsByRefLike", "ref struct", 1)]
    [InlineData("get_IsByRefLike", "generic ref struct", 1)]
    [InlineData("get_IsByRefLike", "typedref", 1)]
    [InlineData("get_IsByRefLike", "struct", 0)]
    [InlineData("get_IsByRefLike", "i4", 0)]
    [InlineData("get_IsByRefLike", "ref struct by reference", 0)]
    public void FoldsEachPropertyAsDotNetReportsIt(string property, string type, int expected)
    {
        var enumType = CliTypeIdentity.Named(Assembly, "Fixtures", "Color", isValueType: true);
        var refStruct = CliTypeIdentity.Named(Assembly, "Fixtures", "Ref", isValueType: true);
        var i4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var identity = type switch
        {
            "enum" => enumType,
            "modified enum" => CliTypeIdentity.Modified(enumType, Type(isValueType: false), isRequired: true),
            "struct" => Type(isValueType: true),
            "i4" => i4,
            "enum array" => CliTypeIdentity.SzArray(enumType),
            "generic" => CliTypeIdentity.GenericInstantiation(Type(isValueType: true), [i4]),
            "generic array" => CliTypeIdentity.SzArray(CliTypeIdentity.GenericInstantiation(Type(isValueType: true), [i4])),
            "System.Int32" => CliTypeIdentity.Named(Assembly, "System", "Int32", isValueType: true),
            "System.Decimal" => CliTypeIdentity.Named(Assembly, "System", "Decimal", isValueType: true),
            "string" => CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false),
            "typedref" => CliTypeIdentity.Primitive("typedref", CliValueKind.ValueType),
            "i4 pointer" => CliTypeIdentity.UnmanagedPointer(i4),
            "ref struct" => refStruct,
            "generic ref struct" => CliTypeIdentity.GenericInstantiation(refStruct, [i4]),
            "generic definition" => CliTypeIdentity.Named(Assembly, "Fixtures", "Pair`1", isValueType: true),
            _ => CliTypeIdentity.ManagedByReference(refStruct),
        };

        var rewritten = Rewriter(property).Rewrite(Body(identity));

        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[2].Operation);
        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[2].Operand).Value);
    }

    [Fact]
    public void FoldsVirtualGetterCall()
    {
        var body = Body(Type(isValueType: true), callOperation: CilOperation.CallVirtual);

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[2].Operation);
    }

    [Fact]
    public void RejectsNullBody()
    {
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    [Fact]
    public void LeavesShortBodyUnchanged()
    {
        var body = new CilMethodBody(Caller, 0, [], []);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void LeavesOpenTypeUnchanged()
    {
        var body = Body(CliTypeIdentity.GenericParameter(method: false, 0));

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void LeavesMalformedInstructionSequenceUnchanged(int malformedPart)
    {
        var instructions = Body(Type(isValueType: true)).Instructions.ToArray();
        instructions[0] = malformedPart switch
        {
            0 => instructions[0] with { Operation = CilOperation.Nop },
            1 => instructions[0] with { Operand = new CilOperand.None() },
            4 => instructions[0] with { NextOffset = 99 },
            _ => instructions[0],
        };
        instructions[1] = malformedPart switch
        {
            2 => instructions[1] with { Operation = CilOperation.Nop },
            5 => instructions[1] with { NextOffset = 99 },
            _ => instructions[1],
        };
        instructions[2] = malformedPart == 3
            ? instructions[2] with { Operation = CilOperation.Nop }
            : instructions[2];
        var body = Body([.. instructions]);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void LeavesBranchEntryIntoSequenceUnchanged()
    {
        var instructions = Body(Type(isValueType: true)).Instructions.Add(
            new(3, 4, CilOperation.Branch, new CilOperand.BranchTarget(2)));
        var body = Body(instructions);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavesExceptionRegionEntryIntoSequenceUnchanged(bool filterEntry)
    {
        var body = Body(Type(isValueType: true)) with
        {
            ExceptionRegions =
            [
                new(
                    CilExceptionRegionKind.Catch,
                    TryOffset: 10,
                    TryLength: 1,
                    HandlerOffset: 20,
                    HandlerLength: 1,
                    CatchType: null,
                    FilterOffset: filterEntry ? 1 : null),
            ],
        };
        if (!filterEntry)
        {
            body = body with
            {
                ExceptionRegions =
                [
                    body.ExceptionRegions[0] with
                    {
                        TryOffset = 1,
                    },
                ],
            };
        }

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void LeavesNonGetterTargetUnchanged(int malformedPart)
    {
        var target = Getter() with
        {
            Definition = malformedPart switch
            {
                1 => Getter().Definition with { IsStatic = true },
                2 => Getter().Definition with { Name = "get_IsInterface" },
                3 => Getter().Definition with { DeclaringType = OtherType },
                _ => Getter().Definition,
            },
            Signature = malformedPart switch
            {
                4 => MethodSignatureModel.Create(CliValueKind.I8),
                5 => MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4),
                _ => Getter().Signature,
            },
        };
        var body = Body(Type(isValueType: true));
        var rewriter = new ClosedTypePropertyCallRewriter(
            new FixedMethodResolver(malformedPart == 0 ? null : target),
            new Symbols(),
            new Definitions());

        Assert.Same(body, rewriter.Rewrite(body));
    }

    private static ClosedTypePropertyCallRewriter Rewriter(string property = "get_IsValueType") => new(
        new FixedMethodResolver(Getter(property)),
        new Symbols(),
        new Definitions());

    private static CilMethodBody Body(CliTypeIdentity type, CilOperation callOperation = CilOperation.Call) =>
        Body(
        [
            new(0, 1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type)),
            new(1, 2, CilOperation.MaterializeType, new CilOperand.None()),
            new(2, 3, callOperation, new CilOperand.None()),
        ]);

    private static CilMethodBody Body(ImmutableArray<CilInstruction> instructions) =>
        new(Caller, 1, [], instructions);

    private static CliTypeIdentity Type(bool isValueType) => CliTypeIdentity.Named(
        Assembly,
        "Fixtures",
        isValueType ? "Value" : "Reference",
        isValueType);

    private static MethodInstanceModel Getter(string property = "get_IsValueType")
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

    private static EntityKey Key(int token) => new(Assembly, token);

    private sealed class FixedMethodResolver(MethodInstanceModel? method) :
        ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => method;
    }

    // Fixtures.Color is an enum and Fixtures.Ref a ref struct, alone or as a generic instantiation's definition.
    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            var definition = identity.Shape == CliTypeShape.GenericInstantiation ? identity.ElementType! : identity;
            return new(Key(0x02000010), "Fixtures", definition.FullName ?? "", identity.IsValueType, [], [])
            {
                IsEnum = definition.FullName == "Fixtures.Color",
                IsByRefLike = definition.FullName == "Fixtures.Ref",
                GenericArity = definition.FullName == "Fixtures.Pair`1" ? 1 : 0,
            };
        }
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key == TypeType
            ? "System.Type"
            : key == OtherType
                ? "Fixtures.Other"
                : "Fixtures.Caller";

        public string Format(MethodDefinitionModel method) =>
            $"{Format(method.DeclaringType)}::{method.Name}";
    }
}
