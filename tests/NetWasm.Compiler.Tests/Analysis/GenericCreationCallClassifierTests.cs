// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static GenericCreationShapes;

public sealed class GenericCreationCallClassifierTests
{
    private readonly IGenericCreationCallClassifier _classifier =
        Assert.IsAssignableFrom<IGenericCreationCallClassifier>(new GenericCreationCallClassifier(new MethodFacts(), new Symbols()));

    [Fact]
    public void TheStaticRuntimeTypeCreationWithThreeParametersIsACreation()
    {
        Assert.True(_classifier.IsCreation(Instruction(5, CilOperation.Call, new CilOperand.MethodInstance(Creation()))));
    }

    [Theory]
    [InlineData("instance")]
    [InlineData("other name")]
    [InlineData("other type")]
    [InlineData("two parameters")]
    [InlineData("call virtual")]
    public void AnyOtherCallIsNone(string call)
    {
        var method = call switch
        {
            "instance" => Creation(isStatic: false),
            "other name" => Creation(name: "CreateInstanceDefaultCtor"),
            "other type" => Creation(declaringType: HelperKey),
            "two parameters" => Creation(parameters: 2),
            _ => Creation(),
        };
        var operation = call == "call virtual" ? CilOperation.CallVirtual : CilOperation.Call;

        Assert.False(_classifier.IsCreation(Instruction(5, operation, new CilOperand.MethodInstance(method))));
    }

    [Fact]
    public void ACallThatResolvesToNoMethodIsNone()
    {
        Assert.False(_classifier.IsCreation(Instruction(5, CilOperation.Call, new CilOperand.None())));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new GenericCreationCallClassifier(null!, new Symbols()));
        Assert.Throws<ArgumentNullException>(() => new GenericCreationCallClassifier(new MethodFacts(), null!));
    }
}
