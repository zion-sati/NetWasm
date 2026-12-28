// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static Paths.JoinedBodies;

public sealed class PassedObjectRoundsTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private readonly Passed _passed = new();

    private CilMethodBody Inline(CilMethodBody body) =>
        new PassedObjectRounds(_passed, new Constructions(), 50).Inline(new(Root, Validated(body)));

    private static CilMethodBody Code(CilBuilder code) => Body(code) with { MethodInstance = Root };

    [Fact]
    public void WhatTheObjectsArePassedToIsInlinedToTheEnd()
    {
        var body = Code(new CilBuilder().New(0).Return());
        _passed.Gives = Code(new CilBuilder().Return());

        Assert.Same(_passed.Gives, Inline(body));
        Assert.Equal((body, 50, FusionStep.MaximumDepth), _passed.Asked);
    }

    [Fact]
    public void ABodyTheInlinerRefusesStays()
    {
        var body = Code(new CilBuilder().New(0).Return());

        Assert.Same(body, Inline(body));
        Assert.NotNull(_passed.Asked);
    }

    [Fact]
    public void ABodyThatMakesNoObjectIsNotRead()
    {
        var body = Code(new CilBuilder().Return());

        Assert.Same(body, Inline(body));
        Assert.Null(_passed.Asked);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new PassedObjectRounds(null!, new Constructions(), 1));
        Assert.Throws<ArgumentNullException>(() => new PassedObjectRounds(_passed, null!, 1));
        Assert.Throws<ArgumentNullException>(() => new PassedObjectRounds(_passed, new Constructions(), 1).Inline(null!));
    }

    private sealed class Passed : IPassedObjectInliner
    {
        public CilMethodBody? Gives { get; set; }

        public (CilMethodBody, int, int)? Asked { get; private set; }

        public PassedObjectInlining Inline(MethodInstanceModel method, CilMethodBody body, int maximumInstructions, int maximumDepth)
        {
            Assert.Same(Root, method);
            Asked = (body, maximumInstructions, maximumDepth);
            return new(Gives, 0, 1);
        }
    }

    private sealed class Constructions : IReplaceableConstructionReader
    {
        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction.Operation == CilOperation.NewObject ? new(Pair, Constructor(1), []) : null;
    }
}
