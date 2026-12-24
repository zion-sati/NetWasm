// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class RuntimeConfigurationRewriterTests
{
    private static readonly MethodSignatureModel ReturnsString = MethodSignatureModel.Create(CliValueKind.ManagedReference);

    [Fact]
    public void ConfigurationPropertiesReturnsEachNameAndValue()
    {
        var rewritten = Rewrite("System", "AppContext", "ConfigurationProperties", isStatic: true, out _);

        Assert.Equal([CilOperation.LoadString, CilOperation.Return], rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.UserString("one\0yes\0two\0\0"), rewritten.Instructions[0].Operand);
        Assert.Equal(1, rewritten.MaxStack);
        Assert.Empty(rewritten.Locals);
    }

    [Theory]
    [InlineData("System", "AppContext", "GetData", true)]
    [InlineData("System", "AppContext", "ConfigurationProperties", false)]
    [InlineData("Program", "AppContext", "ConfigurationProperties", true)]
    public void AnyOtherMethodKeepsItsBody(string typeNamespace, string typeName, string method, bool isStatic) =>
        Assert.Same(Rewrite(typeNamespace, typeName, method, isStatic, out var body), body);

    [Fact]
    public void RejectsAMissingBody() =>
        Assert.Throws<ArgumentNullException>(() => new RuntimeConfigurationRewriter(new DeclaredTypeFixture("System", "AppContext"), []).Rewrite(null!));

    private static CilMethodBody Rewrite(string typeNamespace, string typeName, string method, bool isStatic, out CilMethodBody body)
    {
        var fixture = new DeclaredTypeFixture(typeNamespace, typeName, (method, isStatic, ReturnsString));
        body = Body(Instruction(0, CilOperation.LoadNull), Instruction(1, CilOperation.Return)) with { Method = fixture.Instance(0).Definition };
        return new RuntimeConfigurationRewriter(fixture, [("one", "yes"), ("two", "")]).Rewrite(body);
    }
}
