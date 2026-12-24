// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using static ClosedTypeShapes;

public sealed class ClosedTypePropertyAnswererTests
{
    private readonly IClosedTypePropertyAnswerer _answerer =
        Assert.IsAssignableFrom<IClosedTypePropertyAnswerer>(new ClosedTypePropertyAnswerer(new ClosedTypeDefinitions()));

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void AValueTypeIsOneAndAReferenceTypeIsNot(bool isValueType, bool expected)
    {
        Assert.Equal(expected, _answerer.Answer("get_IsValueType", Type(isValueType)));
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

        Assert.False(_answerer.Answer("get_IsValueType", type));
    }

    // Each property's answer for the shapes a closed type can take, as .NET reports them.
    [Theory]
    [InlineData("get_IsEnum", "enum", true)]
    [InlineData("get_IsEnum", "modified enum", true)]
    [InlineData("get_IsEnum", "struct", false)]
    [InlineData("get_IsEnum", "i4", false)]
    [InlineData("get_IsEnum", "enum array", false)]
    [InlineData("get_IsGenericType", "generic", true)]
    [InlineData("get_IsGenericType", "struct", false)]
    [InlineData("get_IsGenericType", "generic array", false)]
    [InlineData("get_IsGenericType", "generic definition", true)]
    [InlineData("get_IsValueType", "generic definition", true)]
    [InlineData("get_IsEnum", "generic definition", false)]
    [InlineData("get_IsPrimitive", "i4", true)]
    [InlineData("get_IsPrimitive", "System.Int32", true)]
    [InlineData("get_IsPrimitive", "System.Decimal", false)]
    [InlineData("get_IsPrimitive", "string", false)]
    [InlineData("get_IsPrimitive", "typedref", false)]
    [InlineData("get_IsPrimitive", "i4 pointer", false)]
    [InlineData("get_IsByRefLike", "ref struct", true)]
    [InlineData("get_IsByRefLike", "generic ref struct", true)]
    [InlineData("get_IsByRefLike", "typedref", true)]
    [InlineData("get_IsByRefLike", "struct", false)]
    [InlineData("get_IsByRefLike", "i4", false)]
    [InlineData("get_IsByRefLike", "ref struct by reference", false)]
    public void AnswersEachPropertyAsDotNetReportsIt(string property, string type, bool expected)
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

        Assert.Equal(expected, _answerer.Answer(property, identity));
    }

    [Fact]
    public void RequiresATypeDefinitionResolver()
    {
        Assert.Throws<ArgumentNullException>(() => new ClosedTypePropertyAnswerer(null!));
    }
}
