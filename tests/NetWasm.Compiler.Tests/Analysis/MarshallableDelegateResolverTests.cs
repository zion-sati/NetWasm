// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class MarshallableDelegateResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("Delegates");
    private static readonly CliTypeIdentity Callback = CliTypeIdentity.Named(Assembly, "", "Callback", isValueType: false);
    private static readonly CliTypeIdentity Marshaller = CliTypeIdentity.Named(Assembly, "", "Marshaller", isValueType: false);

    // Its stub builds, and so does its callback where it has one: a type that native code cannot call back has none to build.
    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, true, true)]
    [InlineData(true, true, false, false)]
    [InlineData(false, true, true, false)]
    [InlineData(false, false, true, false)]
    public void ATypeWhoseStubAndCallbackBuildHasAMarshaller(bool buildsStub, bool hasCallback, bool buildsCallback, bool isMarshallable)
    {
        var program = new Program(Marshaller)
        {
            HasCallback = hasCallback,
            Unbuilt = [.. buildsStub ? [] : new[] { Program.Stub }, .. buildsCallback ? [] : new[] { Program.NativeCallback }],
        };

        Assert.Equal(isMarshallable ? Marshaller : null, Resolver(program).Resolve(Callback));

        Assert.All(program.Read, method => Assert.Equal(Callback, method.DeclaringType));
        Assert.Equal(buildsStub && hasCallback ? [Program.Stub, Program.NativeCallback] : [Program.Stub],
            program.Read.Select(static method => method.Definition.Key));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ATypeWithoutAMarshallerOrAStubBuildsNothing(bool hasMarshaller, bool hasStub)
    {
        var program = new Program(hasMarshaller ? Marshaller : null) { HasStub = hasStub };

        Assert.Null(Resolver(program).Resolve(Callback));
        Assert.Empty(program.Read);
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var program = new Program(Marshaller);

        Assert.Throws<ArgumentNullException>("marshallers", () => new MarshallableDelegateResolver(null!, program, program, program, program));
        Assert.Throws<ArgumentNullException>("delegates", () => new MarshallableDelegateResolver(program, null!, program, program, program));
        Assert.Throws<ArgumentNullException>("callbacks", () => new MarshallableDelegateResolver(program, program, null!, program, program));
        Assert.Throws<ArgumentNullException>("methods", () => new MarshallableDelegateResolver(program, program, program, null!, program));
        Assert.Throws<ArgumentNullException>("bodies", () => new MarshallableDelegateResolver(program, program, program, program, null!));
        Assert.Throws<ArgumentNullException>("delegateType", () => Resolver(program).Resolve(null!));
    }

    private static MarshallableDelegateResolver Resolver(Program program) => new(program, program, program, program, program);

    // A delegate type's marshaller, stub and callback, each there or not.
    private sealed class Program(CliTypeIdentity? marshaller) :
        INativeDelegateMarshallerResolver, INativeDelegateTypeFinder, INativeCallbackFinder, IMethodRepository, ICalleeMethodBodyReader
    {
        internal static readonly EntityKey Stub = new(Assembly, 0x06000003);
        internal static readonly EntityKey NativeCallback = new(Assembly, 0x06000004);

        internal bool HasStub { get; init; } = true;
        internal bool HasCallback { get; init; }
        internal HashSet<EntityKey> Unbuilt { get; init; } = [];
        internal List<MethodInstanceModel> Read { get; } = [];

        public CliTypeIdentity? Resolve(CliTypeIdentity delegateType) => marshaller;

        MethodDefinitionModel? INativeDelegateTypeFinder.Find(CliTypeIdentity type) =>
            HasStub ? GetMethod(new(Assembly, 0x06000002)) with { NativeDelegateStub = Stub } : null;

        MethodDefinitionModel? INativeCallbackFinder.Find(CliTypeIdentity type) => HasCallback ? GetMethod(NativeCallback) : null;

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, new(Assembly, 0x02000001), "Invoke", false, new(CliValueKind.Void, []), 0);

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new InvalidOperationException();

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            Read.Add(method);
            body = Unbuilt.Contains(method.Definition.Key) ? null : new CilMethodBody(method.Definition, 0, [], []);
            return body is not null;
        }
    }
}
