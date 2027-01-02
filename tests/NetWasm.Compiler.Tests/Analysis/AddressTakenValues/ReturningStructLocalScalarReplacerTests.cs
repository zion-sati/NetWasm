// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// A method that returns a struct gets a ret for each way to its last one before its structs are split, and keeps them when one was.
public sealed class ReturningStructLocalScalarReplacerTests
{
    private static readonly AssemblyIdentity Assembly = new("ReturningStructLocalScalarReplacerUnitTests");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Tests", "Owner", isValueType: false);

    [Theory]
    [InlineData(CliValueKind.ValueType, null, true)]
    [InlineData(CliValueKind.I4, null, false)]
    [InlineData(CliValueKind.Void, null, false)]
    [InlineData(CliValueKind.I4, CliValueKind.ValueType, true)]
    [InlineData(CliValueKind.ValueType, CliValueKind.I4, false)]
    public void OnlyAStructsReturnsAreMadeSeparate(CliValueKind declared, CliValueKind? constructed, bool separate)
    {
        var (body, returning, split) = (Body(1, declared, constructed), Body(2), Body(3));
        var (inner, returns) = (new Step(split), new Step(returning));

        var result = new ReturningStructLocalScalarReplacer(inner, returns).Rewrite(body);

        Assert.Same(split, result);
        Assert.Equal([separate ? returning : body], inner.Bodies);
        Assert.Equal(separate ? [body] : [], returns.Bodies);
    }

    [Fact]
    public void WithoutASplitTheReturnStaysShared()
    {
        var (body, returning) = (Body(1), Body(2));

        Assert.Same(body, new ReturningStructLocalScalarReplacer(new Step(returning), new Step(returning)).Rewrite(body));
    }

    [Fact]
    public void EveryCollaboratorIsRequired()
    {
        var step = new Step(Body(1));
        Assert.Throws<ArgumentNullException>(() => new ReturningStructLocalScalarReplacer(null!, step));
        Assert.Throws<ArgumentNullException>(() => new ReturningStructLocalScalarReplacer(step, null!));
        Assert.Throws<ArgumentNullException>(() => new ReturningStructLocalScalarReplacer(step, step).Rewrite(null!));
    }

    private static CilMethodBody Body(int token, CliValueKind declared = CliValueKind.ValueType, CliValueKind? constructed = null)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), $"M{token}", true,
            MethodSignatureModel.Create(declared), 1);
        return new(method, 1, [], [new(0, 1, CilOperation.Return, new CilOperand.None())])
        {
            MethodInstance = constructed is { } kind ? new(method, Owner, [], MethodSignatureModel.Create(kind)) : null,
        };
    }

    private sealed class Step(CilMethodBody result) : IStructLocalScalarReplacer, IMethodRewriteRule
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Bodies.Add(body);
            return result;
        }
    }
}
