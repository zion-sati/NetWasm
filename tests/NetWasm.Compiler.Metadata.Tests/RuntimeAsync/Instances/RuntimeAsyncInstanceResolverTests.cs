// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Instances;

// The three instances beside a runtime-async method's: its separate body, that body's method, and its resumption stub.
public sealed class RuntimeAsyncInstanceResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("App");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "", "Holder`1", false), [Int32]);
    private static readonly MethodDefinitionModel Method = Definition(1) with { RuntimeAsyncBody = new(Assembly, RuntimeAsyncBodies.Token(0x06000001)) };
    private static readonly MethodDefinitionModel Body = Definition(RuntimeAsyncBodies.Token(1)) with { RuntimeAsyncBodyOf = Method.Key };
    private static readonly MethodDefinitionModel Stub = Definition(RuntimeAsyncResumers.Token(1)) with
    {
        Signature = new(CliTypeIdentity.GenericParameter(method: false, 0), [CliTypeIdentity.GenericParameter(method: true, 0)]),
    };
    private static readonly Repository Methods = new(Method, Body, Stub);

    [Fact]
    public void AMethodsBodyTakesTheCallModeLast()
    {
        var body = new RuntimeAsyncBodyResolver(Methods).Resolve(Instance(Method, [Text]));

        Assert.Equal((Body, Holder), (body.Definition, body.DeclaringType));
        Assert.Equal([Text], body.MethodArguments);
        Assert.Equal([Text, CliTypeIdentity.FromStackKind(CliValueKind.I4)], body.Signature.ParameterSignatureTypes);
    }

    [Fact]
    public void ABodysMethodLosesTheCallMode()
    {
        var method = new RuntimeAsyncOwnerResolver(Methods).Resolve(Instance(Body, [Text, Int32]));

        Assert.Equal((Method, Holder), (method.Definition, method.DeclaringType));
        Assert.Equal([Text], method.MethodArguments);
        Assert.Equal([Text], method.Signature.ParameterSignatureTypes);
    }

    [Fact]
    public void AStubsSignatureIsOverTheInstancesArguments()
    {
        var stub = new RuntimeAsyncResumerResolver(Methods).Resolve(Instance(Method, [Text]));

        Assert.Equal((Stub, Holder), (stub.Definition, stub.DeclaringType));
        Assert.Equal((Int32, Text), (stub.Signature.ReturnSignatureType, stub.Signature.ParameterSignatureTypes.Single()));
    }

    [Fact]
    public void AMethodWithoutTheInstanceAskedForIsRefused()
    {
        Assert.Throws<ArgumentException>("method", () => new RuntimeAsyncBodyResolver(Methods).Resolve(Instance(Body, [Int32])));
        Assert.Throws<ArgumentException>("body", () => new RuntimeAsyncOwnerResolver(Methods).Resolve(Instance(Method, [])));
        Assert.Throws<ArgumentNullException>("method", () => new RuntimeAsyncBodyResolver(Methods).Resolve(null!));
        Assert.Throws<ArgumentNullException>("body", () => new RuntimeAsyncOwnerResolver(Methods).Resolve(null!));
        Assert.Throws<ArgumentNullException>("method", () => new RuntimeAsyncResumerResolver(Methods).Resolve(null!));
    }

    [Fact]
    public void AStubsTokenIsItsMethodsWithOneMoreBit()
    {
        Assert.False(RuntimeAsyncResumers.IsStub(0x06000001));
        Assert.True(RuntimeAsyncResumers.IsStub(RuntimeAsyncResumers.Token(0x06000001)));
        Assert.Equal(0x06000001, RuntimeAsyncResumers.Method(RuntimeAsyncResumers.Token(0x06000001)));
    }

    private static MethodDefinitionModel Definition(int token) =>
        new(new(Assembly, 0x06000000 | token), new(Assembly, 0x02000001), "Run", true, new(Int32, []), 0);

    private static MethodInstanceModel Instance(MethodDefinitionModel definition, ImmutableArray<CliTypeIdentity> parameters) =>
        new(definition, Holder, [Text], new(Int32, parameters));

    private sealed class Repository(params MethodDefinitionModel[] methods) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => methods.Single(method => method.Key == key);
    }
}
