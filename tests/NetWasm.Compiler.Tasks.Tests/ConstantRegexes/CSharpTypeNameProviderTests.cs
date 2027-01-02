// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class CSharpTypeNameProviderTests
{
    private readonly CSharpTypeNameProvider _names = new();

    [Theory]
    [InlineData(PrimitiveTypeCode.Void, "void")]
    [InlineData(PrimitiveTypeCode.Boolean, "bool")]
    [InlineData(PrimitiveTypeCode.Char, "char")]
    [InlineData(PrimitiveTypeCode.Int32, "int")]
    [InlineData(PrimitiveTypeCode.String, "string")]
    [InlineData(PrimitiveTypeCode.Double, "?")]
    public void NamesPrimitives(PrimitiveTypeCode code, string expected) => Assert.Equal(expected, _names.GetPrimitiveType(code));

    // Types no pattern method has get a name that is no type, so a method that has one matches no shape.
    [Fact]
    public void NamesNoOtherKindOfType()
    {
        Assert.All(
            [
                _names.GetArrayType("int", new ArrayShape(2, [], [])), _names.GetByReferenceType("int"),
                _names.GetFunctionPointerType(new MethodSignature<string>(default, "void", 0, 0, ImmutableArray<string>.Empty)),
                _names.GetGenericMethodParameter(null, 0), _names.GetGenericTypeParameter(null, 0), _names.GetModifiedType("a", "int", true),
                _names.GetPinnedType("int"), _names.GetPointerType("int"), _names.GetTypeFromDefinition(null!, default, 0),
                _names.GetTypeFromSpecification(null!, null, default, 0),
            ],
            name => Assert.Equal("?", name));
        Assert.Throws<ArgumentNullException>(() => _names.GetTypeFromReference(null!, default, 0));
    }
}
