// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;
using static NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks.RareBlockKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

public sealed class MovedLoopFieldSelectorTests
{
    private static readonly LoopFieldWriter Writer = new(new StackDepthFitter(Graphs, Stacks));

    // for (...) { basket.stock++; if (basket.stock >= argument) Fill(basket); }: the call goes behind the loop once the stock is in a local.
    [Fact]
    public void TheFieldsOfALoopWhoseRareBlockMovesAreSelected()
    {
        var (body, fields) = Fields(static code => code.Loop(2, Fills).Loop(3, static loop => Fills(loop.Get(6).Read(Goods).Drop())));

        Assert.Equal(3, fields.Count);
        Assert.Equal(fields, Select(body, fields));
    }

    [Fact]
    public void ALoopThatKeepsItsRareBlockKeepsItsLoads()
    {
        var (body, fields) = Fields(static code => code.Loop(2, Fills).Loop(3, static loop => loop.Get(6).Read(Stock).Drop()));

        Assert.Equal(2, fields.Count);
        Assert.Equal(fields.Where(field => field.Loop.Jump == fields.Min(static other => other.Loop.Jump)), Select(body, fields));
    }

    // The loop's own load after the call is moved for the local it has, not for one of the new ones.
    [Fact]
    public void ALoopThatMovesByItselfTellsNothingOfTheFields()
    {
        var body = ObjectLoop();
        var loop = Assert.Single(Baskets.Find(body)!.Loops).Loop;

        Assert.Empty(new MovedLoopFieldSelector(new Unwritten(), Baskets).Select(body, [(loop, null!)]));
    }

    [Fact]
    public void NoFieldsAndNoLoopsAreNone()
    {
        var (body, fields) = Fields(static code => code.Loop(3, static loop => loop.Get(6).Read(Stock).Drop()));

        Assert.Empty(Select(body, []));
        Assert.Empty(Select(body, fields));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var body = Body(static code => code.Int(0).Return());

        Assert.Throws<ArgumentNullException>(() => new MovedLoopFieldSelector(null!, Baskets));
        Assert.Throws<ArgumentNullException>(() => new MovedLoopFieldSelector(Writer, null!));
        Assert.Throws<ArgumentNullException>(() => Select(null!, []));
        Assert.Throws<ArgumentNullException>(() => Select(body, null!));
    }

    private static IReadOnlyList<(RoslynLoop Loop, LoopField Field)> Select(CilMethodBody body, IReadOnlyList<(RoslynLoop Loop, LoopField Field)> fields) =>
        new MovedLoopFieldSelector(Writer, Baskets).Select(body, fields);

    private static int _loops;

    private static CilBuilder Fills(CilBuilder code)
    {
        var over = $"fills{_loops++}";
        return code.Get(6).Get(6).Read(Stock).Int(1).Op(CilOperation.Add).Write(Stock).Get(6).Read(Stock).Argument(0).Branch(CilOperation.BranchIfLessThanSigned, over).Get(6).Call(Fill).Label(over);
    }

    // The fields the loops of a method that makes a Basket can read from locals.
    private static (CilMethodBody Body, IReadOnlyList<(RoslynLoop Loop, LoopField Field)> Fields) Fields(Func<CilBuilder, CilBuilder> write)
    {
        var body = ObjectBody(code => write(code.New(Make).Set(6)).Int(0).Return());
        var layout = new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body);
        var loops = new RoslynLoopFinder().Find(layout);
        var method = ObjectMethods.Read(body, layout, loops)!;
        var finder = new LoopFieldFinder(Paths, new AccessedFieldReader(FieldLocalsKit.Fields),
            new RareLoopInstructionFinder(new SkippableLoopInstructionFinder(new LoopExitFinder())), new CaughtInstructionFinder(), new FieldWriteBackFinder(Paths));
        return (body, [.. loops.Reverse().SelectMany(loop => finder.Find(method, loop).Select(field => (loop, field)))]);
    }

    private sealed class Unwritten : ILoopFieldWriter
    {
        public CilMethodBody Write(CilMethodBody body, IReadOnlyList<(RoslynLoop Loop, LoopField Field)> fields) => body;
    }
}
