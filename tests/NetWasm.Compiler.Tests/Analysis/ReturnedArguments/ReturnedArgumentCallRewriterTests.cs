// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

public sealed class ReturnedArgumentCallRewriterTests
{
    private static readonly MethodInstanceModel Read = Method(1, Number, Ref(Number));
    private static readonly MethodInstanceModel Set = Method(2, ReturnedArgumentsKit.Void, Ref(Number));

    [Fact]
    public void ALentVariablesAddressBecomesItsValue()
    {
        var body = Body([Number], [Number], new CilBuilder().Address(0).Call(Read).Op(CilOperation.Pop).ArgumentAddress(0).Call(Set).Return());
        var rewritten = Rewriter(new(1, Read, [new(0, 0, (false, 0), Number)]), new(4, Set, [new(0, 3, (true, 0), Number)])).Rewrite(body);

        Assert.Equal(["LoadLocal 0", "Call M1[returns 0]", "StoreLocal 1", "LoadLocalAddress 1", "LoadField Item2", "StoreLocal 0", "LoadLocalAddress 1",
            "LoadField Item1", "Pop", "LoadArgument 0", "Call M2[returns 0]", "StoreArgument 0", "Return"], Lines(rewritten));
        Assert.Equal([Number, TwoValues.Type], rewritten.LocalSignatureTypes);
        Assert.Equal([CliValueKind.I4, CliValueKind.ValueType], rewritten.Locals);
        Assert.Equal(body.MaxStack + 1, rewritten.MaxStack);
    }

    [Fact]
    public void ABodyWithoutSuchCallsIsItself()
    {
        var plain = Body([], [Number], new CilBuilder().Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).Return());
        var lending = Body([], [Number], new CilBuilder().Address(0).Call(Set).Return());
        var calls = new Calls([]);

        Assert.Same(plain, Rewriter(calls).Rewrite(plain));
        Assert.Equal(0, calls.Asked);
        Assert.Same(lending, Rewriter(calls).Rewrite(lending));
        Assert.Equal(1, calls.Asked);
        lending = lending with { LocalSignatureTypes = default };
        Assert.Same(lending, Rewriter(calls).Rewrite(lending));
        Assert.Equal(1, calls.Asked);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var origins = new StackValueOriginAnalysis();
        var calls = new Calls([]);
        var writer = new ReturnedArgumentCallWriter(new TwoValues());
        var splicer = new ReplacedInstructionSplicer();
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallRewriter(null!, new StraightStacks(), origins, calls, writer, splicer));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallRewriter(graphs, null!, origins, calls, writer, splicer));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallRewriter(graphs, new StraightStacks(), null!, calls, writer, splicer));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallRewriter(graphs, new StraightStacks(), origins, null!, writer, splicer));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallRewriter(graphs, new StraightStacks(), origins, calls, null!, splicer));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentCallRewriter(graphs, new StraightStacks(), origins, calls, writer, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter(calls).Rewrite(null!));
    }

    private static ReturnedArgumentCallRewriter Rewriter(params ReturnedArgumentCall[] calls) => Rewriter(new Calls([.. calls]));

    private static ReturnedArgumentCallRewriter Rewriter(Calls calls) => new(new ControlFlowGraphBuilderFactory().Create(), new StraightStacks(),
        new StackValueOriginAnalysis(), calls, new ReturnedArgumentCallWriter(new TwoValues()), new ReplacedInstructionSplicer());

    private sealed class Calls(ImmutableArray<ReturnedArgumentCall> found) : IReturnedArgumentCallFinder
    {
        public int Asked { get; private set; }

        public ImmutableArray<ReturnedArgumentCall> Find(AddressedBody body)
        {
            Asked++;
            return found;
        }
    }
}
