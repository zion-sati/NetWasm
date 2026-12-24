// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

// The body throws the exception .NET throws for what is missing, with its message; each exception is found once.
public sealed class MissingMemberBodyBuilderTests
{
    [Theory]
    [InlineData(MissingMemberKind.Method, "System.MissingMethodException", "Method not found: 'Gone'.")]
    [InlineData(MissingMemberKind.Field, "System.MissingFieldException", "Field not found: 'Gone'.")]
    [InlineData(MissingMemberKind.Type, "System.TypeLoadException", "Could not load type 'Gone' from assembly 'Library'.")]
    public void TheBodyThrowsWhatDotNetThrows(MissingMemberKind kind, string exception, string message)
    {
        var source = new ExceptionSource();
        var builder = new MissingMemberBodyBuilder(source, null!, source);
        var method = Method("Caller");
        var missing = new MissingMemberReference(kind, "Gone", "Caller", 0, "") { Assembly = "Library" };

        var body = builder.Build(method, missing);
        builder.Build(method, missing);

        Assert.Same(method, body.MethodInstance);
        Assert.Same(method.Definition, body.Method);
        Assert.Equal([CilOperation.LoadString, CilOperation.NewObject, CilOperation.Throw], body.Instructions.Select(static instruction => instruction.Operation));
        Assert.Same(missing, body.MissingMember);
        Assert.Equal(message, Assert.IsType<CilOperand.UserString>(body.Instructions[0].Operand).Value);
        var constructor = Assert.IsType<CilOperand.MethodInstance>(body.Instructions[1].Operand).Value;
        Assert.Equal((ExceptionSource.MessageConstructor, exception), (constructor.Definition.Key.MetadataToken, constructor.DeclaringType.FullName));
        Assert.Equal([exception], source.Lookups);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var builder = new MissingMemberBodyBuilder(null!, null!, null!);

        Assert.Throws<ArgumentNullException>("method", () => builder.Build(null!, new(MissingMemberKind.Field, "", "", 0, "")));
        Assert.Throws<ArgumentNullException>("missing", () => builder.Build(Method("Caller"), null!));
    }
}
