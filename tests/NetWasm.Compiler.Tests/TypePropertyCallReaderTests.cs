// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using static ClosedTypeShapes;

public sealed class TypePropertyCallReaderTests
{
    private static readonly CilInstruction Call = new(2, 3, CilOperation.Call, new CilOperand.None());

    [Theory]
    [InlineData("get_IsValueType")]
    [InlineData("get_IsEnum")]
    [InlineData("get_IsGenericType")]
    [InlineData("get_IsPrimitive")]
    [InlineData("get_IsByRefLike")]
    public void ReadsTheNameOfEachPropertyItAnswers(string property)
    {
        Assert.Equal(property, Create(Getter(property)).Read(Call));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void AnyOtherCallIsNone(int malformedPart)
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

        Assert.Null(Create(malformedPart == 0 ? null : target).Read(Call));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new TypePropertyCallReader(null!, new ClosedTypeSymbols()));
        Assert.Throws<ArgumentNullException>(() => new TypePropertyCallReader(new ClosedTypeFixedMethods(null), null!));
    }

    private static ITypePropertyCallReader Create(MethodInstanceModel? target) =>
        Assert.IsAssignableFrom<ITypePropertyCallReader>(
            new TypePropertyCallReader(new ClosedTypeFixedMethods(target), new ClosedTypeSymbols()));
}
