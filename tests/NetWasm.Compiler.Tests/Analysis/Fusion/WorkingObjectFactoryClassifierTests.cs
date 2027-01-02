// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class WorkingObjectFactoryClassifierTests
{
    private static readonly CilOperand Working = new CilOperand.MethodInstance(Constructor(1));
    private static readonly CilOperand Filling = new CilOperand.MethodInstance(Constructor(4));
    private static readonly MethodInstanceModel Make = Returning(CliValueKind.ManagedReference);

    [Fact]
    public void AMethodThatAlwaysReturnsANewObjectMakesIt()
    {
        Assert.True(Makes(New(new()).Return()));
        Assert.True(Makes(New(new()).Op(CilOperation.Nop).Return()));
        Assert.True(Makes(New(new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")).Return()
            .Label("other").Op(CilOperation.NewObject, Working).Return()));
    }

    [Fact]
    public void OnePathThatReturnsAnythingElseIsTooMany()
    {
        Assert.False(Makes(New(new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "none")).Return()
            .Label("none").Op(CilOperation.LoadNull).Return()));
        Assert.False(Makes(New(new()).Op(CilOperation.Pop).Op(CilOperation.LoadNull).Return()));
        Assert.False(Makes(New(new()).Op(CilOperation.Pop).Local(CilOperation.LoadLocal, 0).Return()));
        Assert.False(Makes(new CilBuilder().Op(CilOperation.NewObject, Filling).Return()));
    }

    // Once a choice of two things is decided, the one that is left still goes through the local both had.
    [Fact]
    public void AnObjectThatGoesThroughALocalRightBeforeTheReturnIsTheNewOne()
    {
        Assert.True(Makes(Stored(new(), 0).Local(CilOperation.LoadLocal, 0).Return()));
        Assert.True(Makes(Stored(new(), 0).Op(CilOperation.Nop).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Nop).Return()));
        Assert.False(Makes(Stored(new(), 0).Local(CilOperation.LoadLocal, 1).Return()));
        Assert.False(Makes(Stored(new(), 0).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadLocal, 0).Return()));
        Assert.False(Makes(Stored(new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "end"), 0)
            .Label("end").Local(CilOperation.LoadLocal, 0).Return()));
        Assert.False(Makes(Stored(new CilBuilder().Branch(CilOperation.Branch, "make").Label("store").Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocal, 0).Return().Label("make"), 1).Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "store")));
    }

    // cached ?? new Pair()
    [Fact]
    public void AReturnABranchEntersReturnsWhatTheBranchBrings() =>
        Assert.False(Makes(New(new CilBuilder().Local(CilOperation.LoadArgument, 0).Op(CilOperation.Duplicate)
            .Branch(CilOperation.BranchIfTrue, "end").Op(CilOperation.Pop)).Label("end").Return()));

    [Fact]
    public void AMethodThatOnlyThrowsMakesNone() => Assert.False(Makes(New(new()).Op(CilOperation.Throw)));

    [Fact]
    public void AReturnAtTheStartReturnsNothingMadeHere() =>
        Assert.False(Makes(New(new CilBuilder().Branch(CilOperation.Branch, "make").Label("end").Return().Label("make")).Op(CilOperation.Pop)
            .Branch(CilOperation.Branch, "end")));

    // The specialized body is the one a caller gets.
    [Fact]
    public void TheSpecializedBodyIsRead()
    {
        var parts = new Parts { Body = Body(New(new()).Return()), Specialized = Body(new CilBuilder().Op(CilOperation.LoadNull).Return()) };

        Assert.False(Create(parts).Makes(Make));
    }

    [Fact]
    public void WhatTheOthersAcceptIsNotReadAgain()
    {
        var parts = new Parts { Others = true };

        Assert.True(Create(parts).Makes(Make));
        Assert.Equal(0, parts.Reads);
    }

    [Fact]
    public void OnlyAMethodWithABodyThatReturnsAnObjectIsRead()
    {
        var parts = new Parts { Body = Body(New(new()).Return()) };

        Assert.False(Create(parts).Makes(Returning(CliValueKind.I4)));
        Assert.False(Create(parts).Makes(Make with { Definition = Make.Definition with { RelativeVirtualAddress = 0 } }));
        Assert.Equal(0, parts.Reads);
        Assert.False(Create(new Parts()).Makes(Make));
    }

    // Specializing costs more than looking for a construction.
    [Fact]
    public void AMethodWithoutAConstructionIsNotSpecialized()
    {
        var parts = new Parts { Body = Body(new CilBuilder().Op(CilOperation.LoadNull).Return()) };

        Assert.False(Create(parts).Makes(Make));
        Assert.Equal((1, 0), (parts.Reads, parts.Specializations));
    }

    [Fact]
    public void EachMethodIsReadOnce()
    {
        var parts = new Parts { Body = Body(New(new()).Return()) };
        var classifier = Create(parts);

        Assert.True(classifier.Makes(Make));
        Assert.True(classifier.Makes(Make));
        Assert.Equal(1, parts.Reads);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var parts = new Parts();

        Assert.Throws<ArgumentNullException>("others", () => new WorkingObjectFactoryClassifier(null!, parts, parts, parts, parts));
        Assert.Throws<ArgumentNullException>("bodies", () => new WorkingObjectFactoryClassifier(parts, null!, parts, parts, parts));
        Assert.Throws<ArgumentNullException>("specializer", () => new WorkingObjectFactoryClassifier(parts, parts, null!, parts, parts));
        Assert.Throws<ArgumentNullException>("entries", () => new WorkingObjectFactoryClassifier(parts, parts, parts, null!, parts));
        Assert.Throws<ArgumentNullException>("constructors", () => new WorkingObjectFactoryClassifier(parts, parts, parts, parts, null!));
        Assert.Throws<ArgumentNullException>("method", () => Create(parts).Makes(null!));
    }

    private static MethodInstanceModel Returning(CliValueKind kind)
    {
        var method = Method(2, "Make", isStatic: true, Pair);
        var signature = method.Signature with { ReturnType = kind };
        return method with { Signature = signature, Definition = method.Definition with { Signature = signature } };
    }

    private static CilBuilder Stored(CilBuilder code, int local) => New(code).Local(CilOperation.StoreLocal, local);

    private static CilBuilder New(CilBuilder code) => code.Op(CilOperation.NewObject, Working);

    private static bool Makes(CilBuilder code) => Create(new Parts { Body = Body(code) }).Makes(Make);

    private static WorkingObjectFactoryClassifier Create(Parts parts) => new(parts, parts, parts, parts, parts);

    private sealed class Parts : IObjectFactoryClassifier, ICalleeMethodBodyReader, IMethodSpecializer, INonFallthroughEntryFinder, IWorkingConstructorReader
    {
        public bool Others { get; init; }

        public CilMethodBody? Body { get; init; }

        public CilMethodBody? Specialized { get; init; }

        public int Reads { get; private set; }

        public int Specializations { get; private set; }

        public bool Makes(MethodInstanceModel method) => Others;

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new NotSupportedException();

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            Reads++;
            return (body = Body) is not null;
        }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Specializations++;
            return Specialized ?? body;
        }

        public IReadOnlySet<int> Find(CilMethodBody body) => new NonFallthroughEntryFinder().Find(body);

        public MethodInstanceModel? Read(CilInstruction instruction) =>
            instruction.Operation == CilOperation.NewObject && instruction.Operand == Working ? Constructor(1) : null;
    }
}
