// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshFieldLoadRewriterTests
{
    // Gives the loads by offset, and counts the bodies it is asked about.
    private sealed class Loads(params (int Offset, FreshFieldLoad Load)[] loads) : IFreshFieldLoadFinder
    {
        public int Asked { get; private set; }

        public IReadOnlyDictionary<int, FreshFieldLoad> Find(CilMethodBody body)
        {
            Asked++;
            return loads.ToDictionary(static load => load.Offset, static load => load.Load);
        }
    }

    private static readonly FreshFieldLoad Five = new(CilOperation.LoadInt32, new CilOperand.ConstantI4(5));

    private static CilMethodBody Code(params CilOperation[] prefixes) => Body(prefixes.Aggregate(new CilBuilder().New(0).Load(0),
        static (code, prefix) => code.Op(prefix)).Access(CilOperation.LoadField, First).Op(CilOperation.Pop)
        .Branch(CilOperation.Branch, "end").Label("end").Return());

    [Fact]
    public void AReadBecomesTheValue()
    {
        var rewritten = new FreshFieldLoadRewriter(new Loads((3, Five))).Rewrite(Code());

        Assert.Equal([CilOperation.NewObject, CilOperation.StoreLocal, CilOperation.LoadLocal, CilOperation.Pop, CilOperation.LoadInt32,
            CilOperation.Pop, CilOperation.Branch, CilOperation.Return], rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(5), rewritten.Instructions[4].Operand);
        Assert.Equal(new CilOperand.BranchTarget(rewritten.Instructions[7].Offset), rewritten.Instructions[6].Operand);
    }

    // A volatile read stays one.
    [Fact]
    public void APrefixedReadStays()
    {
        var body = Code(CilOperation.Volatile);

        Assert.Same(body, new FreshFieldLoadRewriter(new Loads((4, Five))).Rewrite(body));
    }

    [Fact]
    public void ABodyWithNothingToFindIsNotRead()
    {
        var finder = new Loads();
        var rewriter = new FreshFieldLoadRewriter(finder);
        var (noRead, noObject) = (Body(new CilBuilder().New(0).Return()),
            Body(new CilBuilder().Load(0).Access(CilOperation.LoadField, First).Op(CilOperation.Pop).Return()));

        Assert.Same(noRead, rewriter.Rewrite(noRead));
        Assert.Same(noObject, rewriter.Rewrite(noObject));
        Assert.Equal(0, finder.Asked);
        var body = Code();
        Assert.Same(body, rewriter.Rewrite(body));
        Assert.Equal(1, finder.Asked);
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new FreshFieldLoadRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldLoadRewriter(new Loads()).Rewrite(null!));
    }
}
