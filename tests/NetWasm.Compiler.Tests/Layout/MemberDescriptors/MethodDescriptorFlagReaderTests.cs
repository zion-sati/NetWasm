// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class MethodDescriptorFlagReaderTests
{
    private static readonly CliTypeIdentity Parameter = CliTypeIdentity.GenericParameter(true, 0);

    [Theory]
    [InlineData("instance", "None")]
    [InlineData("static", "Static")]
    [InlineData("public", "Public")]
    [InlineData("generic definition", "GenericMethod, GenericMethodDefinition")]
    [InlineData("generic instance", "GenericMethod")]
    [InlineData("open declaring type", "ContainsGenericParameters")]
    [InlineData("open return", "ContainsGenericParameters")]
    [InlineData("open parameter", "ContainsGenericParameters")]
    public void AMethodsFlagsSayWhatItIs(string shape, string expected)
    {
        var definition = DescriptorShapes.Definition("Run");
        var method = DescriptorShapes.Instance(definition);
        method = shape switch
        {
            "static" => method with { Definition = definition with { IsStatic = true } },
            "public" => method with { Definition = definition with { IsPublic = true } },
            "generic definition" => method with { Definition = definition with { GenericArity = 1 } },
            "generic instance" => method with
            {
                Definition = definition with { GenericArity = 1 },
                MethodArguments = [DescriptorShapes.Integer],
            },
            "open declaring type" => method with
            {
                DeclaringType = CliTypeIdentity.GenericInstantiation(DescriptorShapes.Owner, [Parameter]),
            },
            "open return" => method with { Signature = new MethodSignatureModel(Parameter, []) },
            "open parameter" => method with
            {
                Signature = new MethodSignatureModel(DescriptorShapes.Integer, [DescriptorShapes.Integer, Parameter]),
            },
            _ => method,
        };

        Assert.Equal(Enum.Parse<RuntimeMemberDescriptorFlags>(expected), new MethodDescriptorFlagReader(DescriptorShapes.Program()).Read(method));
    }

    [Fact]
    public void AMethodAnExpressionRunsIsExecutable()
    {
        var method = DescriptorShapes.Method("Run");
        var program = DescriptorShapes.Program() with
        {
            MemberExecution = MemberExecutionPlan.Empty with
            {
                Methods = ImmutableDictionary<string, MemberMethodExecutionPlan>.Empty
                    .Add(method.CanonicalName, new(method, method, RequiresDispatch: false, [])),
            },
        };

        Assert.Equal(RuntimeMemberDescriptorFlags.ExpressionExecutable, new MethodDescriptorFlagReader(program).Read(method));
    }

    [Fact]
    public void AMethodIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => new MethodDescriptorFlagReader(DescriptorShapes.Program()).Read(null!));
}
