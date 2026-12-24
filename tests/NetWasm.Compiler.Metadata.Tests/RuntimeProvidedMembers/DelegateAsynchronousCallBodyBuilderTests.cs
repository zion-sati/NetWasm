// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

// BeginInvoke and EndInvoke throw PlatformNotSupportedException, as in .NET; its constructor is found once.
public sealed class DelegateAsynchronousCallBodyBuilderTests
{
    [Fact]
    public void TheBodyThrowsPlatformNotSupported()
    {
        var source = new ExceptionSource();
        var builder = new DelegateAsynchronousCallBodyBuilder(source, null!, source);
        var method = Method("BeginInvoke");

        var body = builder.Build(method);
        builder.Build(Method("EndInvoke"));

        Assert.Same(method, body.MethodInstance);
        Assert.Same(method.Definition, body.Method);
        Assert.Equal([CilOperation.LoadString, CilOperation.NewObject, CilOperation.Throw], body.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal("Operation is not supported on this platform.", Assert.IsType<CilOperand.UserString>(body.Instructions[0].Operand).Value);
        var constructor = Assert.IsType<CilOperand.MethodInstance>(body.Instructions[1].Operand).Value;
        Assert.Equal((ExceptionSource.MessageConstructor, "System.PlatformNotSupportedException"),
            (constructor.Definition.Key.MetadataToken, constructor.DeclaringType.FullName));
        Assert.Equal(["System.PlatformNotSupportedException"], source.Lookups);
    }

    [Fact]
    public void TheMethodIsRequired() =>
        Assert.Throws<ArgumentNullException>("method", () => new DelegateAsynchronousCallBodyBuilder(null!, null!, null!).Build(null!));
}
