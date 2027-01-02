// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static LocalValueFixtures;

// The rules together, with what they leave unread or only popped taken out after each round.
public sealed class LocalValueRulesTests
{
    private static readonly IMethodRewriteRule[] Rules = LocalValueRulesFactory.Create(Graphs,
        [new UnreachedStoreRewriter(Graphs, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder()), new PoppedValues()]);

    private static CilMethodBody Rewritten(CilMethodBody body)
    {
        IntegerCode.Validate(body);
        var rewritten = Rules.Aggregate(body, static (body, rule) => rule.Rewrite(body));
        IntegerCode.Validate(rewritten);
        return rewritten;
    }

    private static HashSet<int> Loaded(CilMethodBody body) =>
    [
        .. body.Instructions.Where(static instruction => instruction.Operation == CilOperation.LoadLocal)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value),
    ];

    // An iterator over numbers: 0 is its state, 1 the index, 2 a copy of the state, and 3 what the consumer adds up. A match goes
    // on through the code that works the index out of the state, a miss past it.
    [Fact]
    public void AnIteratorsStateAndIndexBecomeOneCounter()
    {
        var body = Ints(new IntegerCode().Ld(1).Store(0).Ld(0).Store(1).Ld(0).Store(3).Go(CilOperation.Branch, "test")
            .Label("next").Load(1).Op(CilOperation.StoreArgument, 1).Load(0).Store(2).Load(2).Ld(1).Op(CilOperation.Add).Store(0).Load(2).Store(1)
            .Arg(1).Ld(1).Op(CilOperation.BitwiseAnd).Go(CilOperation.BranchIfFalse, "test").Load(3).Arg(1).Op(CilOperation.Add).Store(3)
            .Load(0).Ld(1).Op(CilOperation.Subtract).Store(1)
            .Label("test").Load(1).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "next").Load(3).Op(CilOperation.Return));

        var rewritten = Rewritten(body);

        Assert.Equal([1, 3], Loaded(rewritten).Order());
        Assert.Equal(2, rewritten.Instructions.Count(static instruction => instruction.Operation == CilOperation.Add));
        for (var a = -1; a < 9; a++) Assert.Equal(IntegerCode.Run(body, a, 0, 0), IntegerCode.Run(rewritten, a, 0, 0));
    }

    // Programs of copies, constants and additions that may wrap, over four locals, with loops, tests, and protected blocks that
    // a division leaves, between them.
    [Fact]
    public void EveryProgramKeepsItsResult()
    {
        var (changed, guarded) = (0, 0);
        for (var seed = 0; seed < 1200; seed++)
        {
            var body = Program(new Random(seed));
            var rewritten = Rewritten(body);
            if (!ReferenceEquals(body, rewritten)) (changed, guarded) = (changed + 1, guarded + (body.ExceptionRegions.IsEmpty ? 0 : 1));
            for (var a = -1; a < 4; a++)
            {
                Assert.Equal((seed, a, IntegerCode.Run(body, a, 5, 9)), (seed, a, IntegerCode.Run(rewritten, a, 5, 9)));
            }
        }
        Assert.InRange(changed, 400, 1200);
        Assert.InRange(guarded, 100, 1200);
    }

    // Each loop counts an argument down, so every program ends, and only code a catch covers divides, by one that may be 0.
    private static CilMethodBody Program(Random random)
    {
        var code = new IntegerCode();
        for (var local = 0; local < 4; local++) code.Ld(random.Next(3)).Store(local);
        var labels = 0;
        var regions = new List<Func<CilExceptionRegion>>();
        Statements(depth: 0, caught: false);
        code.Load(0).Load(1).Op(CilOperation.Add).Load(2).Ld(3).Op(CilOperation.Subtract).Op(CilOperation.BitwiseOr).Load(3).Op(CilOperation.Add)
            .Op(CilOperation.Return);
        return Ints(code, _ => [.. regions.Select(static region => region())]);

        int Number() => random.Next(10) switch { 0 => int.MaxValue, 1 => int.MinValue, _ => random.Next(3) };

        void Statements(int depth, bool caught)
        {
            for (var count = random.Next(2, 7); count > 0; count--)
            {
                var (kind, to, from) = (random.Next(depth < 2 ? 10 : 6), random.Next(4), random.Next(4));
                switch (kind)
                {
                    case 0:
                        code.Ld(Number()).Store(to);
                        break;
                    case 1:
                        code.Load(from).Store(to);
                        break;
                    case 2:
                        code.Arg(random.Next(3)).Store(to);
                        break;
                    case 3 when caught:
                        code.Ld(9).Arg(random.Next(3)).Op(CilOperation.Divide).Store(to);
                        break;
                    case 3 or 4 or 5:
                        code.Load(from).Ld(Number()).Op(random.Next(2) == 0 ? CilOperation.Add : CilOperation.Subtract).Store(to);
                        break;
                    case 6:
                        var after = $"after{labels++}";
                        code.Load(from).Go(random.Next(2) == 0 ? CilOperation.BranchIfTrue : CilOperation.BranchIfFalse, after);
                        Statements(depth + 1, caught);
                        code.Label(after);
                        break;
                    case 7:
                        var (loop, argument) = ($"loop{labels++}", 1 + depth);
                        code.Ld(random.Next(1, 4)).Op(CilOperation.StoreArgument, argument).Label(loop);
                        Statements(depth + 1, caught);
                        code.Arg(argument).Ld(1).Op(CilOperation.Subtract).Op(CilOperation.StoreArgument, argument).Arg(argument).Ld(0)
                            .Go(CilOperation.BranchIfGreaterThanSigned, loop);
                        break;
                    default:
                        Protected(depth + 1, caught, catches: kind == 8);
                        break;
                }
            }
        }

        void Protected(int depth, bool caught, bool catches)
        {
            var (start, handler, end) = ($"try{labels}", $"handler{labels}", $"end{labels++}");
            // No branch may go to the block's first instruction, so something is ahead of it, which may be a store that goes.
            var held = random.Next(4);
            code.Load(held).Store(held).Label(start);
            Statements(depth, caught || catches);
            code.Go(CilOperation.Leave, end).Label(handler);
            if (catches) code.Op(CilOperation.Pop);
            Statements(depth, caught);
            if (catches) code.Go(CilOperation.Leave, end);
            else code.Op(CilOperation.EndFinally);
            code.Label(end);
            regions.Add(() => new(catches ? CilExceptionRegionKind.Catch : CilExceptionRegionKind.Finally, code[start], code[handler] - code[start],
                code[handler], code[end] - code[handler], null, null)
            {
                CatchTypeIdentity = catches ? CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false) : null,
            });
        }
    }

    // Drops what is only popped, as the dead value pass does. No branch in these programs goes between a value and its pop.
    private sealed class PoppedValues : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body)
        {
            while (body.Instructions.Skip(1).Index().FirstOrDefault(pair => pair.Item.Operation == CilOperation.Pop && Pushes(body.Instructions[pair.Index].Operation))
                is { Item: not null, Index: var value })
            {
                var binary = body.Instructions[value].Operation is CilOperation.Add or CilOperation.Subtract;
                var pop = body.Instructions[value + 1];
                body = RenumberedInstructions.Splice(body, [.. body.Instructions.Select((instruction, index) =>
                    index == value || index == value + 1 ? binary ? [pop] : new List<CilInstruction>() : [instruction])]);
            }
            return body;
        }

        // What pushes a value and does nothing else: no division, and no exception a handler starts with.
        private static bool Pushes(CilOperation operation) => operation is CilOperation.Add or CilOperation.Subtract or
            CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadInt32;
    }
}
