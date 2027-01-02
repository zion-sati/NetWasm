// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class NewObjectLocalFinderTests
{
    private readonly NewObjectLocalFinder _finder = new(new NonFallthroughEntryFinder(), new LocalUseReader(), new Constructions());

    // The locals found, in order; one of Other's objects is marked.
    private string Find(CilBuilder code) => string.Join(" ", _finder.Find(Body(code.Return())).OrderBy(static local => local.Key)
        .Select(static local => local.Key + (local.Value == Other ? "!" : "")));

    // Method 1 constructs a Pair, method 2 an Other and method 3 what no locals can replace.
    private static CilBuilder Made(CilBuilder code, int local, int constructor = 1) => code.New(local, Constructor(constructor));

    [Fact]
    public void ALocalOfNewObjectsIsFoundWithItsCopies()
    {
        Assert.Equal("0", Find(Made(new(), 0)));
        Assert.Equal("0 1! 2", Find(Made(Made(Made(new(), 0), 0).Copy(0, 2), 1, 2)));
        // A copy of a copy, whatever the order.
        Assert.Equal("0 1 2", Find(new CilBuilder().Copy(1, 2).Copy(0, 1).Load(0).Op(CilOperation.Pop).New(0, Constructor(1))));
    }

    [Fact]
    public void ALocalOfAnythingElseIsNotFoundNorItsCopies()
    {
        Assert.Equal("", Find(new CilBuilder().Copy(0, 1)));
        Assert.Equal("", Find(Made(new(), 0, 3).Copy(0, 1)));
        Assert.Equal("", Find(Made(new(), 0).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0).Copy(0, 1).Copy(1, 2)));
        Assert.Equal("0", Find(Made(new(), 0).Copy(0, 1).Copy(2, 1)));
        Assert.Equal("", Find(Made(new(), 0).Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Copy(0, 1)));
    }

    [Fact]
    public void ALocalOfTwoClassesIsNotFound()
    {
        Assert.Equal("", Find(Made(Made(new(), 0), 0, 2)));
        Assert.Equal("0 1!", Find(Made(Made(new(), 0), 1, 2).Copy(0, 2).Copy(1, 2)));
    }

    // Another path brings the store a value of its own.
    [Fact]
    public void AStoreAnotherPathReachesIsOfAnything() =>
        Assert.Equal("", Find(new CilBuilder().Op(CilOperation.LoadNull).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "store").Op(CilOperation.Pop)
            .Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1))).Label("store").Local(CilOperation.StoreLocal, 0)));

    // What a body starts with is stored nothing by the code before it.
    [Fact]
    public void AStoreTheBodyStartsWithIsOfAnything() => Assert.Equal("", Find(new CilBuilder().Local(CilOperation.StoreLocal, 0)));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var entries = new NonFallthroughEntryFinder();
        var uses = new LocalUseReader();

        Assert.Throws<ArgumentNullException>(() => new NewObjectLocalFinder(null!, uses, new Constructions()));
        Assert.Throws<ArgumentNullException>(() => new NewObjectLocalFinder(entries, null!, new Constructions()));
        Assert.Throws<ArgumentNullException>(() => new NewObjectLocalFinder(entries, uses, null!));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));
    }

    private sealed class Constructions : IReplaceableConstructionReader
    {
        public ReplaceableConstruction? Read(CilInstruction instruction) => instruction.Operand is CilOperand.MethodInstance { Value: var made }
            ? (made.Definition.Key.MetadataToken & 0xff) switch
            {
                1 => new(Pair, made, []),
                2 => new(Other, made, []),
                _ => null,
            }
            : null;
    }
}
