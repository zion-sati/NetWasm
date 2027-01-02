// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static ReadHoistingTestSupport;
using Code = (CilOperation Operation, CilOperand Operand);

// The read hoister's rules over in-memory loops of `static void M(Holder h, int go, long wide, float real, Pair pair)`,
// each `br test; nop; body; test; pop; ldarg.1; brtrue 1; ret` with a test that leaves one value. What moves is what the
// copy ahead of the entry jump computes. LoopInvariantReadHoisterShapeTests covers the loops C# compiles to.
public sealed class LoopInvariantReadHoisterRuleTests
{
    private const string Count = "LoadArgument 0; LoadField count";

    // Integer operations of one kind move with their operands; another kind, a mix, a slot the body gives no type, a
    // shift by a long or a conversion of a float leaves the field read to move alone.
    [Theory]
    [InlineData("add", Count + "; LoadInt32 1; Add; StoreLocal 1")]
    [InlineData("wide-add", "LoadArgument 0; LoadField wide; LoadArgument 2; Add; StoreLocal 1")]
    [InlineData("mixed-add", Count + "; StoreLocal 1")]
    [InlineData("real-add", "LoadArgument 0; LoadField real; StoreLocal 1")]
    [InlineData("untyped-left", Count + "; StoreLocal 1")]
    [InlineData("untyped-right", Count + "; StoreLocal 1")]
    [InlineData("shift", Count + "; LoadInt32 2; ShiftLeft; StoreLocal 1")]
    [InlineData("wide-shift", Count + "; StoreLocal 1")]
    [InlineData("untyped-shift", Count + "; StoreLocal 1")]
    [InlineData("narrow", "LoadArgument 0; LoadField wide; ConvertInt32; StoreLocal 1")]
    [InlineData("real-narrow", "LoadArgument 0; LoadField real; StoreLocal 1")]
    [InlineData("widen", Count + "; ConvertInt64; StoreLocal 1")]
    [InlineData("real-widen", "LoadArgument 0; LoadField real; StoreLocal 1")]
    [InlineData("compare", Count + "; LoadInt32 3; CompareEqual; StoreLocal 1")]
    public void OperationsMoveWithOperandsOfOneIntegerKind(string shape, string moved) =>
        Assert.Equal(moved, Moved(Operations[shape]));

    private static readonly Dictionary<string, Code[]> Operations = new()
    {
        ["add"] = [Arg(0), ReadCount, Int(1), Op(CilOperation.Add)],
        ["wide-add"] = [Arg(0), ReadWide, Arg(2), Op(CilOperation.Add)],
        ["mixed-add"] = [Arg(0), ReadCount, Arg(2), Op(CilOperation.Add)],
        ["real-add"] = [Arg(0), ReadReal, Arg(3), Op(CilOperation.Add)],
        ["untyped-left"] = [Local(CilOperation.LoadLocal, 0), Arg(0), ReadCount, Op(CilOperation.Add)],
        ["untyped-right"] = [Arg(0), ReadCount, Local(CilOperation.LoadLocal, 0), Op(CilOperation.Add)],
        ["shift"] = [Arg(0), ReadCount, Int(2), Op(CilOperation.ShiftLeft)],
        ["wide-shift"] = [Arg(0), ReadCount, Arg(2), Op(CilOperation.ShiftLeft)],
        ["untyped-shift"] = [Arg(0), ReadCount, Local(CilOperation.LoadLocal, 0), Op(CilOperation.ShiftLeft)],
        ["narrow"] = [Arg(0), ReadWide, Op(CilOperation.ConvertInt32)],
        ["real-narrow"] = [Arg(0), ReadReal, Op(CilOperation.ConvertInt32)],
        ["widen"] = [Arg(0), ReadCount, Op(CilOperation.ConvertInt64)],
        ["real-widen"] = [Arg(0), ReadReal, Op(CilOperation.ConvertInt64)],
        ["compare"] = [Arg(0), ReadCount, Int(3), Op(CilOperation.CompareEqual)],
    };

    // An operation's operands must each be a value the loop does not change, one right after the other with only nops
    // between them; a nop between them moves too.
    [Theory]
    [InlineData("nop-between", Count + "; Nop; LoadInt32 1; Add; StoreLocal 1")]
    [InlineData("apart", Count + "; StoreLocal 1")]
    [InlineData("changing-operand", Count + "; StoreLocal 1")]
    public void AnOperationMovesOnlyOfAdjacentInvariantOperands(string shape, string moved) =>
        Assert.Equal(moved, Moved(Adjacency[shape]));

    private static readonly Dictionary<string, Code[]> Adjacency = new()
    {
        ["nop-between"] = [Arg(0), ReadCount, Op(CilOperation.Nop), Int(1), Op(CilOperation.Add)],
        // h.count + go, with a second go pushed and popped between them.
        ["apart"] = [Arg(0), ReadCount, Arg(1), Arg(1), Op(CilOperation.Pop), Op(CilOperation.Add)],
        // h.count + go / 1: a division may throw, so its value is not moved.
        ["changing-operand"] = [Arg(0), ReadCount, Arg(1), Int(1), Op(CilOperation.Divide), Op(CilOperation.Add)],
    };

    // isinst moves with the value it tests when it tests a reference type with no generic parameter in it, of a
    // value whose type is a reference type.
    [Theory]
    [InlineData("isinst", "LoadArgument 0; LoadField item; IsInstance Holder; StoreLocal 1")]
    [InlineData("isinst-value-type", "LoadArgument 0; LoadField item; StoreLocal 1")]
    [InlineData("isinst-generic", "LoadArgument 0; LoadField item; StoreLocal 1")]
    [InlineData("isinst-pointer", "LoadArgument 0; LoadField item; StoreLocal 1")]
    [InlineData("isinst-no-type", "LoadArgument 0; LoadField item; StoreLocal 1")]
    [InlineData("isinst-of-value", "")]
    [InlineData("isinst-of-untyped", "")]
    public void ATypeTestMovesOfAReferenceTestedAgainstAReferenceType(string shape, string moved) =>
        Assert.Equal(moved, Moved(TypeTests[shape]));

    private static readonly Dictionary<string, Code[]> TypeTests = new()
    {
        ["isinst"] = [Arg(0), ReadItem, Test(Holder)],
        ["isinst-value-type"] = [Arg(0), ReadItem, Test(Pair)],
        ["isinst-generic"] = [Arg(0), ReadItem, Test(OpenList)],
        ["isinst-pointer"] = [Arg(0), ReadItem, Test(CliTypeIdentity.UnmanagedPointer(I4))],
        ["isinst-no-type"] = [Arg(0), ReadItem, (CilOperation.IsInstance, new CilOperand.Entity(HolderKey))],
        ["isinst-of-value"] = [Arg(4), Test(Holder)],
        ["isinst-of-untyped"] = [Local(CilOperation.LoadLocal, 0), Test(Holder)],
    };

    // A field read moves when its value can be held in a local: a number or a reference type with no generic parameter
    // in it. A slot the body gives no type still has its field read moved from the test, which runs first anyway.
    [Theory]
    [InlineData("untyped-owner", "LoadLocal 0; LoadField count; StoreLocal 1")]
    [InlineData("open-generic", "")]
    public void AFieldReadMovesWhenALocalCanHoldIt(string shape, string moved) =>
        Assert.Equal(moved, Moved(shape == "open-generic" ? [Arg(0), ReadOpen] : [Local(CilOperation.LoadLocal, 0), ReadCount]));

    // A static moves unless the loop stores it, changes every field, or reads it volatile.
    [Theory]
    [InlineData("static", "LoadStaticField shared; StoreLocal 1")]
    [InlineData("stored", "")]
    [InlineData("everything", "")]
    [InlineData("volatile", "")]
    public void AStaticMovesUnlessTheLoopMayChangeIt(string shape, string moved)
    {
        Code[] body = shape switch
        {
            "stored" => [Int(1), WriteShared],
            "everything" => [Op(CilOperation.LoadNull), Op(CilOperation.LoadNull), Int(0), Op(CilOperation.CopyBlock)],
            _ => [],
        };
        Code[] test = shape == "volatile" ? [Op(CilOperation.Volatile), ReadShared] : [ReadShared];

        Assert.Equal(moved, Moved(test, body));
    }

    // A prefixed read stays in the loop, though the test's read of the same static or field moves: a volatile static read,
    // and a volatile or unaligned field read.
    [Theory]
    [InlineData("volatile static")]
    [InlineData("volatile field")]
    [InlineData("unaligned field")]
    public void APrefixedReadStaysInTheLoop(string shape)
    {
        var (test, read) = shape == "volatile static" ? (new[] { ReadShared }, ReadShared) : (new[] { Arg(0), ReadCount }, ReadCount);
        var prefix = shape.StartsWith("unaligned", StringComparison.Ordinal) ? CilOperation.Unaligned : CilOperation.Volatile;
        Code[] body = shape == "volatile static"
            ? [Op(prefix), read, Op(CilOperation.Pop)]
            : [Arg(0), Op(prefix), read, Op(CilOperation.Pop)];
        var source = Body([To(CilOperation.Branch, 2 + body.Length), Op(CilOperation.Nop), .. body, .. test, Op(CilOperation.Pop),
            Arg(1), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)]);

        var instructions = Hoister().Rewrite(source).Instructions;

        var moved = instructions.TakeWhile(static instruction => instruction.Operation != CilOperation.Branch).ToArray();
        Assert.Contains(moved, instruction => instruction.Operation == read.Operation);
        var prefixed = instructions.IndexOf(Assert.Single(instructions, instruction => instruction.Operation == prefix));
        Assert.Equal(read.Operation, instructions[prefixed + 1].Operation);
    }

    // Stores of whole values of a value type, which a pointer into them may see, leave an object's field read to move.
    [Fact]
    public void StoresOfValuesLeaveAnObjectsFieldsToMove() =>
        Assert.Equal(Count + "; StoreLocal 1", Moved([Arg(0), ReadCount], [Arg(0), Arg(4), WriteBox, Arg(0), Arg(4), WriteBox]));

    // A loop whose stack effects are not all known moves nothing: a call no one resolves, or an instruction that takes a
    // value the entry jump carried in.
    [Fact]
    public void ALoopWithAnUnknownStackEffectMovesNothing()
    {
        Assert.Equal("", Moved([Arg(0), ReadCount], [(CilOperation.Call, new CilOperand.MethodInstance(Unresolved))]));

        // ldc.i4 7; br test; body: nop; test: h.count + (carried); ldarg.1; brtrue body; pop; ret.
        var carried = Body([Int(7), To(CilOperation.Branch, 3), Op(CilOperation.Nop), Arg(0), ReadCount, Op(CilOperation.Add),
            Arg(1), To(CilOperation.BranchIfTrue, 2), Op(CilOperation.Pop), Op(CilOperation.Return)]);
        Assert.Same(carried, Hoister().Rewrite(carried));
    }

    private static readonly MethodInstanceModel Unresolved = new(
        new(new(Fixture, 0x06000002), HolderKey, "Unresolved", true, MethodSignatureModel.Create(CliValueKind.Void), 1),
        Holder, [], MethodSignatureModel.Create(CliValueKind.Void));

    // In a loop whose test passes on entry the body's first read runs first on the first iteration, so it moves though
    // nothing proves h not null; not after an instruction that may throw, nor when the first test fails.
    [Theory]
    [InlineData("entered", "LoadInt32 1; StoreLocal 0; LoadArgument 0; LoadField count; StoreLocal 1")]
    [InlineData("throws-after", "LoadInt32 1; StoreLocal 0; LoadArgument 0; LoadField count; StoreLocal 1")]
    [InlineData("throws-before", "")]
    [InlineData("zero-trip", "")]
    public void AnEnteredLoopsFirstBodyReadMovesWithoutANullProof(string shape, string moved)
    {
        Code[] read = [Arg(0), ReadCount, Op(CilOperation.Pop)];
        Code[] division = [Arg(1), Arg(1), Op(CilOperation.Divide), Op(CilOperation.Pop)];
        Code[] body = shape switch
        {
            "throws-after" => [.. read, .. division],
            "throws-before" => [.. division, .. read],
            _ => read,
        };
        // ldc first; stloc.0; br test; body; test: ldloc.0; ldc 5; blt body; ret.
        var source = Body([Int(shape == "zero-trip" ? 5 : 1), Local(CilOperation.StoreLocal, 0), To(CilOperation.Branch, 3 + body.Length),
            .. body, Local(CilOperation.LoadLocal, 0), Int(5), To(CilOperation.BranchIfLessThanSigned, 3), Op(CilOperation.Return)],
            locals: [I4]);

        Assert.Equal(moved, Prefix(source));
    }

    // The text of what the rewrite puts ahead of the entry jump; empty when it moves nothing.
    private static string Moved(Code[] test, Code[]? body = null)
    {
        body ??= [];
        var condition = 2 + body.Length;
        return Prefix(Body([To(CilOperation.Branch, condition), Op(CilOperation.Nop), .. body, .. test, Op(CilOperation.Pop), Arg(1),
            To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)]));
    }

    // The text of the rewritten body up to its first jump; empty when the rewrite changes nothing.
    private static string Prefix(CilMethodBody source)
    {
        var rewritten = Hoister().Rewrite(source);
        return ReferenceEquals(rewritten, source)
            ? ""
            : string.Join("; ", rewritten.Instructions.TakeWhile(static instruction => instruction.Operation != CilOperation.Branch)
                .Select(static instruction => instruction.Operand switch
                {
                    CilOperand.Index { Value: var index } => $"{instruction.Operation} {index}",
                    CilOperand.ConstantI4 { Value: var value } => $"{instruction.Operation} {value}",
                    CilOperand.FieldInstance { Value: var field } => $"{instruction.Operation} {field.Definition.Name}",
                    CilOperand.TypeIdentity { Value: var type } => $"{instruction.Operation} {(type == Holder ? "Holder" : type.CanonicalName)}",
                    _ => $"{instruction.Operation}",
                }));
    }

    private static LoopInvariantReadHoister Hoister()
    {
        var facts = new Facts();
        return new(new FieldLoadEffectsFactory(new NoCalls(), new PureMathCallClassifier(), NoVersionMarks.Instance, facts, new FieldStorageClassifier(), FieldStoreFixtures.Places(facts, facts), FixedStaticAccessInitializers.Running, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder()),
            new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(), new HandlerInstructionFinder(), new SkippableLoopInstructionFinder(new LoopExitFinder()),
            new LoopReadEffectSummarizer(new LoopExitFinder()),
            new InvariantReadRunFinder(new InvariantRunReader(FieldStoreFixtures.Containers(facts, facts), new FieldStorageClassifier(), facts, facts),
                new BlockEndStackEffectResolver(new StackEffectResolver(new NoCalls()))),
            new HoistableReadSelector(new AnticipatedReadProver(), new LoopEntryProver(new IntegerComparisonOperationDecider(), new SlotDeclaredTypeReader(new ArgumentTypeReader())), facts), new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder(), NoEntryObjects.Instance, true);
    }
}
