// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantComparisonEvaluatorTests;

public sealed class RuntimePropertyEvaluatorTests
{
    private static readonly MethodSignatureModel ValueOfName = StringMethod("ConfiguredValue", true, Text).Signature;

    // The first property of the name, as the search in CoreLib finds it, and null for a name the project does not set.
    [Theory]
    [InlineData("one", "yes")]
    [InlineData("two", "")]
    [InlineData("ONE", null)]
    [InlineData("three", null)]
    public void AConstantNamesValueIsKnown(string name, string? value) =>
        Assert.Equal(value is null ? new ScalarConstant.Null() : new ScalarConstant.String(value),
            Evaluate("System", "AppContext", "ConfiguredValue", true, [new ScalarConstant.String(name)]));

    [Theory]
    [InlineData("System", "AppContext", "GetData", true)]
    [InlineData("System", "AppContext", "ConfiguredValue", false)]
    [InlineData("Program", "AppContext", "ConfiguredValue", true)]
    public void AnyOtherMethodIsNotKnown(string typeNamespace, string typeName, string method, bool isStatic) =>
        Assert.Null(Evaluate(typeNamespace, typeName, method, isStatic, [new ScalarConstant.String("one")]));

    [Fact]
    public void ANameThatIsNoLiteralIsNotKnown()
    {
        Assert.Null(Evaluate("System", "AppContext", "ConfiguredValue", true, [new ScalarConstant.Null()]));
        Assert.Null(Evaluate("System", "AppContext", "ConfiguredValue", true, []));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var fixture = new DeclaredTypeFixture("System", "AppContext", ("ConfiguredValue", true, ValueOfName));
        Assert.Throws<ArgumentNullException>(() => new RuntimePropertyEvaluator(null!, []));
        var properties = new RuntimePropertyEvaluator(fixture, []);
        Assert.Throws<ArgumentNullException>(() => properties.Evaluate(null!, []));
        Assert.Throws<ArgumentNullException>(() => properties.Evaluate(fixture.Instance(0), null!));
    }

    private static ScalarConstant? Evaluate(string typeNamespace, string typeName, string method, bool isStatic,
        IReadOnlyList<ScalarConstant> arguments)
    {
        var fixture = new DeclaredTypeFixture(typeNamespace, typeName, (method, isStatic, ValueOfName));
        return new RuntimePropertyEvaluator(fixture, [("one", "yes"), ("two", ""), ("one", "no")]).Evaluate(fixture.Instance(0), arguments);
    }
}
