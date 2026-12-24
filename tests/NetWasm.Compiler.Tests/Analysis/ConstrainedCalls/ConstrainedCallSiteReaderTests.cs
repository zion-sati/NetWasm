// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

public sealed class ConstrainedCallSiteReaderTests
{
    private static readonly CliTypeIdentity Constrained = Named("Constrained", true);
    private readonly MethodDefinitionModel _declaration = Method(10, 20);
    private readonly MethodDefinitionModel _implementation = Method(11, 100);

    private ConstrainedCallSiteReader Create(TypeDefinitionModel concrete, out RecordingTargets targets, out MapMethods methods)
    {
        targets = new RecordingTargets(_implementation);
        methods = new MapMethods(_declaration);
        return new ConstrainedCallSiteReader(new MapDefinitions((Constrained, concrete)), methods, targets);
    }

    private CilMethodBody ConstrainedBody(CilOperand? operand = null, CilOperation operation = CilOperation.Call) =>
        Body(Prefix(Constrained), Call(operation, operand ?? new CilOperand.Entity(_declaration.Key)));

    [Fact]
    public void ReadsTheCallItsPrefixItsTypesAndTheImplementationItResolvesTo()
    {
        var concrete = Type(100, true);
        var body = ConstrainedBody();
        var reader = Create(concrete, out var targets, out _);

        var site = reader.Read(body, 1);

        Assert.NotNull(site);
        Assert.Equal(1, site.Index);
        Assert.Equal(body.Instructions[0], site.Prefix);
        Assert.Equal(body.Instructions[1], site.Call);
        Assert.Equal(Constrained, site.ConstrainedType);
        Assert.Same(concrete, site.ConcreteType);
        Assert.Same(_declaration, site.Declaration);
        Assert.Same(_implementation, site.Implementation);
        Assert.Equal(targets.Request!.ConstrainedType, site.ConstrainedType);
        Assert.Same(concrete, targets.Request.ConcreteType);
        Assert.Same(_declaration, targets.Request.Declaration);
    }

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.LoadFunction)]
    public void ReadsEachOperationThatCallsOrTakesTheAddressOfAMethod(CilOperation operation)
    {
        var reader = Create(Type(100, true), out _, out _);

        var site = reader.Read(ConstrainedBody(operation: operation), 1);

        Assert.Equal(operation, site!.Call.Operation);
    }

    [Fact]
    public void ReadsNothingFromAnInstructionThatIsNotACall()
    {
        var reader = new ConstrainedCallSiteReader(new RejectingDefinitions(), new RejectingMethods(), new RejectingTargets());
        var body = Body(Prefix(Constrained), Call(CilOperation.Nop, new CilOperand.None()));

        Assert.Null(reader.Read(body, 1));
    }

    [Fact]
    public void ReadsNothingFromACallWithoutAConstrainedPrefix()
    {
        var reader = new ConstrainedCallSiteReader(new RejectingDefinitions(), new RejectingMethods(), new RejectingTargets());
        var body = Body(new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None()), Call(CilOperation.Call, new CilOperand.Entity(_declaration.Key)));

        Assert.Null(reader.Read(body, 1));
    }

    [Fact]
    public void ReadsNothingFromAPrefixThatNamesNoType()
    {
        var reader = new ConstrainedCallSiteReader(new RejectingDefinitions(), new RejectingMethods(), new RejectingTargets());
        var body = Body(new CilInstruction(0, 1, CilOperation.Constrained, new CilOperand.None()), Call(CilOperation.Call, new CilOperand.Entity(_declaration.Key)));

        Assert.Null(reader.Read(body, 1));
    }

    [Fact]
    public void ReadsNothingFromATypeThatIsNotClosed()
    {
        var reader = new ConstrainedCallSiteReader(new RejectingDefinitions(), new RejectingMethods(), new RejectingTargets());
        var body = Body(Prefix(CliTypeIdentity.GenericParameter(false, 0)), Call(CilOperation.Call, new CilOperand.Entity(_declaration.Key)));

        Assert.Null(reader.Read(body, 1));
    }

    [Fact]
    public void ClosesTheConstrainedTypeOverTheEnclosingMethodsArguments()
    {
        var enclosing = Instance(Method(1, 2, "Host", true, arity: 1), CliTypeIdentity.GenericInstantiation(Named("Generic"), [IntType]), LongType);
        var body = Body(Prefix(CliTypeIdentity.GenericParameter(true, 0)), Call(CilOperation.Call, new CilOperand.Entity(_declaration.Key))) with
        {
            MethodInstance = enclosing,
        };
        var reader = new ConstrainedCallSiteReader(new MapDefinitions((LongType, Type(100, true))), new MapMethods(_declaration), new RecordingTargets(_implementation));

        var site = reader.Read(body, 1);

        Assert.Equal(LongType, site!.ConstrainedType);
    }

    [Fact]
    public void ClosesTheConstrainedTypeOverTheEnclosingTypesArguments()
    {
        var enclosing = Instance(Method(1, 2, "Host", true), CliTypeIdentity.GenericInstantiation(Named("Generic"), [IntType]));
        var body = Body(Prefix(CliTypeIdentity.GenericParameter(false, 0)), Call(CilOperation.Call, new CilOperand.Entity(_declaration.Key))) with
        {
            MethodInstance = enclosing,
        };
        var reader = new ConstrainedCallSiteReader(new MapDefinitions((IntType, Type(100, true))), new MapMethods(_declaration), new RecordingTargets(_implementation));

        var site = reader.Read(body, 1);

        Assert.Equal(IntType, site!.ConstrainedType);
    }

    [Fact]
    public void TakesTheDeclarationFromTheMethodInstanceACallNames()
    {
        var instance = Instance(_declaration, Named("Declaring"));
        var reader = Create(Type(100, true), out _, out var methods);

        var site = reader.Read(ConstrainedBody(new CilOperand.MethodInstance(instance)), 1);

        Assert.Same(_declaration, site!.Declaration);
        Assert.Empty(methods.Asked);
    }

    [Fact]
    public void TakesTheDeclarationFromTheRepositoryWhenTheCallNamesAnEntity()
    {
        var reader = Create(Type(100, true), out _, out var methods);

        reader.Read(ConstrainedBody(), 1);

        Assert.Equal([_declaration.Key], methods.Asked);
    }

    [Fact]
    public void RejectsACallThatNamesNoMethod()
    {
        var reader = Create(Type(100, true), out _, out _);

        var failure = Assert.Throws<InvalidOperationException>(() => reader.Read(ConstrainedBody(new CilOperand.None()), 1));

        Assert.Equal("constrained call has no method operand", failure.Message);
    }

    [Fact]
    public void ReadsNothingFromAnInstanceMethodOfAnUnsealedReferenceType()
    {
        var targets = new RejectingTargets();
        var reader = new ConstrainedCallSiteReader(new MapDefinitions((Constrained, Type(100, false))), new MapMethods(_declaration), targets);

        Assert.Null(reader.Read(ConstrainedBody(), 1));
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void ReadsAMethodThatCannotDispatchOnAnotherRuntimeType(bool isValueType, bool isSealed, bool isStatic)
    {
        var declaration = Method(10, 20, isStatic: isStatic);
        var reader = new ConstrainedCallSiteReader(
            new MapDefinitions((Constrained, Type(100, isValueType, isSealed))), new MapMethods(declaration), new RecordingTargets(_implementation));

        var site = reader.Read(Body(Prefix(Constrained), Call(CilOperation.Call, new CilOperand.Entity(declaration.Key))), 1);

        Assert.NotNull(site);
    }

    [Fact]
    public void TakesTheTypeArgumentsOfAGenericConstrainedTypeAndNoneOtherwise()
    {
        var generic = CliTypeIdentity.GenericInstantiation(Named("Box"), [IntType, LongType]);
        var reader = new ConstrainedCallSiteReader(new MapDefinitions((generic, Type(100, true)), (Constrained, Type(100, true))), new MapMethods(_declaration), new RecordingTargets(_implementation));

        var closed = reader.Read(Body(Prefix(generic), Call(CilOperation.Call, new CilOperand.Entity(_declaration.Key))), 1);
        var plain = reader.Read(ConstrainedBody(), 1);

        Assert.Equal([IntType, LongType], closed!.TypeArguments.ToArray());
        Assert.Empty(plain!.TypeArguments);
    }

    [Fact]
    public void AsksTheTargetResolverForTheMethodAndTypeArgumentsAndTheSignatureOfAGenericCall()
    {
        var instance = Instance(_declaration, Named("Declaring"), LongType);
        var generic = CliTypeIdentity.GenericInstantiation(Named("Box"), [IntType]);
        var targets = new RecordingTargets(_implementation);
        var reader = new ConstrainedCallSiteReader(new MapDefinitions((generic, Type(100, true))), new MapMethods(_declaration), targets);

        var site = reader.Read(Body(Prefix(generic), Call(CilOperation.Call, new CilOperand.MethodInstance(instance))), 1);

        Assert.Equal([IntType], targets.Request!.TypeArguments.ToArray());
        Assert.Equal([LongType], targets.Request.MethodArguments.ToArray());
        Assert.Equal(instance.Signature, targets.Request.CallSignature);
        Assert.Equal([LongType], site!.MethodArguments.ToArray());
    }

    [Fact]
    public void AsksTheTargetResolverForTheDeclarationsSignatureWhenTheCallNamesAnEntity()
    {
        var reader = Create(Type(100, true), out var targets, out _);

        var site = reader.Read(ConstrainedBody(), 1);

        Assert.Equal(_declaration.Signature, targets.Request!.CallSignature);
        Assert.Empty(targets.Request.MethodArguments);
        Assert.Empty(site!.MethodArguments);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var definitions = new MapDefinitions();

        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallSiteReader(null!, new MapMethods(), new RejectingTargets()));
        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallSiteReader(definitions, null!, new RejectingTargets()));
        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallSiteReader(definitions, new MapMethods(), null!));
    }
}
