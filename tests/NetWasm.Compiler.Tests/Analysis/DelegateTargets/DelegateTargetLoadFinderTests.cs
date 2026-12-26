// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.DelegateTargets;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DelegateTargets;

using static DelegateTargetTestKit;

// Each load of a known delegate's target counts where the delegate is over an instance method of a class, nothing writes the
// argument that holds it, and the local it goes to holds nothing else.
public sealed class DelegateTargetLoadFinderTests
{
    private static readonly KnownArgument First = new(0, Delegate());

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void FindsTheLoadsOfKnownTargets(string shape)
    {
        var (body, expected) = Cases[shape];

        Assert.Equal(expected, string.Join(" ", Finder().Find(body).Select(static load =>
            $"{load.Start}-{load.End}:{load.Argument}>{load.Local}")));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var program = new Repository();
        Assert.Throws<ArgumentNullException>(() => new DelegateTargetLoadFinder(null!, program, new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new DelegateTargetLoadFinder(program, null!, new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new DelegateTargetLoadFinder(program, program, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private static readonly Dictionary<string, (CilMethodBody Body, string Expected)> Cases = new()
    {
        ["one load"] = (Body(static code => code.Load(0, 1).Return(), First), "0-2:0>1"),
        ["nops between"] = (Body(static code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.Nop)
            .Op(CilOperation.LoadField, new CilOperand.Entity(Target)).Op(CilOperation.Nop).Local(CilOperation.StoreLocal, 1).Return(), First),
            "0-4:0>1"),
        ["two loads to one local"] = (Body(static code => code.Load(0, 1).Load(0, 1).Return(), First), "0-2:0>1 3-5:0>1"),
        ["loads of two delegates"] = (Body(static code => code.Load(0, 1).Load(1, 2).Return(), First, new KnownArgument(1, Delegate())),
            "0-2:0>1 3-5:1>2"),
        ["two delegates' targets in one local"] = (Body(static code => code.Load(0, 1).Load(1, 1).Load(0, 2).Return(), First,
            new KnownArgument(1, Delegate())), "6-8:0>2"),
        ["a local something else is stored to"] = (Body(static code => code.Load(0, 1).Op(CilOperation.LoadNull)
            .Local(CilOperation.StoreLocal, 1).Load(0, 2).Return(), First), "5-7:0>2"),
        ["a local whose address is taken"] = (Body(static code => code.Load(0, 1).Local(CilOperation.LoadLocalAddress, 1)
            .Op(CilOperation.Pop).Return(), First), ""),
        ["a pinned local"] = (Body(static code => code.Load(0, 1).Return(), KnownArgumentSet.Of([First]), [1]), ""),
        ["an argument the method writes"] = (Body(static code => code.Load(0, 1).Op(CilOperation.LoadNull)
            .Local(CilOperation.StoreArgument, 0).Return(), First), ""),
        ["an argument whose address is taken"] = (Body(static code => code.Load(0, 1).Local(CilOperation.LoadArgumentAddress, 0)
            .Op(CilOperation.Pop).Return(), First), ""),
        ["another argument the method writes"] = (Body(static code => code.Load(0, 1).Op(CilOperation.LoadNull)
            .Local(CilOperation.StoreArgument, 1).Return(), First), "0-2:0>1"),
        ["a delegate not known"] = (Body(static code => code.Load(1, 1).Return(), First), ""),
        ["no known arguments"] = (Body(static code => code.Load(0, 1).Return()), ""),
        ["no method instance"] = (Body(static code => code.Load(0, 1).Return(), First) with { MethodInstance = null }, ""),
        ["a known argument that is no delegate"] = (Body(static code => code.Load(0, 1).Return(), new KnownArgument(0, KnownNull.Instance)), ""),
        ["a delegate over a static method"] = (Body(static code => code.Load(0, 1).Return(), new KnownArgument(0, Delegate(isStatic: true))), ""),
        ["a delegate over a struct's method"] = (Body(static code => code.Load(0, 1).Return(), new KnownArgument(0, Delegate(isValueType: true))), ""),
        ["another field"] = (Body(static code => code.Load(0, 1, Other).Return(), First), ""),
        ["a program's own delegate type"] = (Body(static code => code.Load(0, 1, OwnTarget).Return(), First), ""),
        ["a store with nothing before it"] = (Body(static code => code.Local(CilOperation.StoreLocal, 1).Load(0, 1).Return(), First), ""),
        ["the target of a local's delegate"] = (Body(static code => code.Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadField, new CilOperand.Entity(Target)).Local(CilOperation.StoreLocal, 1).Return(), First), ""),
        // choose ? g : f, whose join is the field read: the argument right before it is only one of the two.
        ["a branch into the load"] = (Body(static code => code.Local(CilOperation.LoadArgument, 1).Op(CilOperation.LoadInt32, 0)
            .Branch(CilOperation.BranchIfFalse, "read").Op(CilOperation.Pop).Local(CilOperation.LoadArgument, 0).Label("read")
            .Op(CilOperation.LoadField, new CilOperand.Entity(Target)).Local(CilOperation.StoreLocal, 1).Return(), First), ""),
        ["a branch to the load"] = (Body(static code => code.Label("start").Load(0, 1).Branch(CilOperation.Branch, "start"), First), "0-2:0>1"),
    };
}
