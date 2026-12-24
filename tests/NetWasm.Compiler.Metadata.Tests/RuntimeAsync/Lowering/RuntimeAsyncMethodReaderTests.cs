// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncMethodReaderTests
{
    private readonly FakeStackTypes _stackTypes = new();

    private RuntimeAsyncMethodReader Reader(params MethodDefinitionModel[] methods) =>
        new(new RuntimeAsyncOwnerResolver(new FakeMethodRepository(methods)), new RuntimeAsyncResumerResolver(new FakeMethodRepository(methods)), _stackTypes, new RuntimeAsyncRejectionBuilder(new FakeSymbols()));

    [Fact]
    public void ReadsAMethodsTaskShapeAndItsResultAsAStackType()
    {
        var method = Method("Run", TaskOf(Struct("Color")), [Reference]);

        var read = Reader().Read(method);

        Assert.Same(method, read.Method);
        Assert.Same(method, read.Lowered);
        Assert.Same(method, read.Resumes);
        Assert.Equal(Integer, read.Result);
        Assert.Equal(method.Signature.ReturnSignatureType, read.ReturnType);
        Assert.Equal([Reference], read.Parameters);
    }

    [Fact]
    public void ReadsATaskWithNoResult() => Assert.Null(Reader().Read(Method("Run", Task())).Result);

    [Fact]
    public void ReadsTheMethodWhoseSeparateBodyItIs()
    {
        var original = Method("Run", Task(), [Reference], token: 0x06000002);
        var body = With(Method("Run", Task(), [Reference, Integer], token: 0x06000003),
            definition => definition with { RuntimeAsyncBodyOf = original.Definition.Key });

        var read = Reader(original.Definition).Read(body);

        Assert.Same(body, read.Method);
        Assert.Equal(original.Definition, read.Lowered.Definition);
        Assert.Equal([Reference], read.Parameters);
    }

    [Fact]
    public void ResumesThroughAStubWhereADelegateCannotTakeTheParameters()
    {
        var method = Method("Run", Task(), [.. Enumerable.Repeat(Reference, 17)]);
        var stub = Method("Run$resume", Task(), [], token: 0x46000001);

        var read = Reader(stub.Definition).Read(method);

        Assert.Equal(stub.Definition, read.Resumes.Definition);
        Assert.Same(method, read.Lowered);
    }

    [Fact]
    public void RejectsAMethodThatReturnsNoTask()
    {
        var exception = Assert.Throws<CompilerException>(() => Reader().Read(Method("Run", Integer)));

        Assert.Contains("returns neither a Task nor a ValueTask", exception.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsAParameterTakenByReference()
    {
        var method = Method("Run", Task(), [CliTypeIdentity.ManagedByReference(Integer)]);

        var exception = Assert.Throws<CompilerException>(() => Reader().Read(method));

        Assert.Contains("takes a parameter by reference", exception.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var methods = new FakeMethodRepository();
        var rejections = new RuntimeAsyncRejectionBuilder(new FakeSymbols());
        var owners = new RuntimeAsyncOwnerResolver(methods);
        var resumers = new RuntimeAsyncResumerResolver(methods);

        Assert.Throws<ArgumentNullException>("owners", () => new RuntimeAsyncMethodReader(null!, resumers, _stackTypes, rejections));
        Assert.Throws<ArgumentNullException>("resumers", () => new RuntimeAsyncMethodReader(owners, null!, _stackTypes, rejections));
        Assert.Throws<ArgumentNullException>("stackTypes", () => new RuntimeAsyncMethodReader(owners, resumers, null!, rejections));
        Assert.Throws<ArgumentNullException>("rejections", () => new RuntimeAsyncMethodReader(owners, resumers, _stackTypes, null!));
    }

    // Every value type resolves to an int, as an enum's underlying integer would.
    private sealed class FakeStackTypes : IMetadataStackTypeResolver
    {
        public CliTypeIdentity Resolve(CliTypeIdentity type) => type.IsValueType ? Integer : type;

        public CliTypeIdentity Resolve(CliTypeIdentity type, CliGenericContext genericContext) =>
            throw new NotSupportedException();

        public MethodSignatureModel Resolve(MethodSignatureModel signature) => throw new NotSupportedException();

        public MethodSignatureModel Resolve(MethodSignatureModel signature, CliGenericContext genericContext) =>
            throw new NotSupportedException();
    }
}
