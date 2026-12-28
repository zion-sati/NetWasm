// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class DelegateObjectFinderTests
{
    private static readonly DelegateObjectFinder Finder = new(new FilledObjectFinder());

    private static CilBuilder New(CilBuilder code) => code.Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1)));

    private static CilBuilder Function(CilBuilder code) =>
        code.Op(CilOperation.LoadFunction, new CilOperand.MethodInstance(Method(3, "Test", isStatic: false, Pair)));

    // Without the return that ends the body.
    private static int Find(CilBuilder code)
    {
        var instructions = Body(code.Return()).Instructions;
        return Finder.Find(instructions, instructions.Length - 2);
    }

    [Fact]
    public void TheObjectADelegateIsOverIsFound()
    {
        var filled = New(new()).Op(CilOperation.Duplicate).Local(CilOperation.LoadArgument, 0).Access(CilOperation.StoreField, First);

        Assert.Equal(0, Find(New(Function(New(new())))));
        Assert.Equal(0, Find(New(Function(filled))));
    }

    [Fact]
    public void AnythingElseIsFoundAsAnyObject()
    {
        Assert.Equal(1, Find(New(New(new()))));
        Assert.Equal(1, Find(Function(New(new()))));
        Assert.Equal(1, Find(New(Function(new()))));
    }

    [Fact]
    public void ArgumentsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("objects", () => new DelegateObjectFinder(null!));
        Assert.Throws<ArgumentNullException>("instructions", () => Finder.Find(null!, 0));
    }
}
