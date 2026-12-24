// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// What a loop writes: each local or argument it stores with the count and the last store's place, and the locals and
// arguments whose address it takes. Instructions outside the loop do not count, and a local and an argument with the
// same number are two slots.
public sealed class LoopWriteSummarizerTests
{
    [Fact]
    public void LoopWritesAreSummarized()
    {
        // Local 2 is stored before the loop; inside it, local 1 twice, local 3's address, argument 0 stored and
        // argument 1's address taken; the counter (local 0) once. Local 2 is only read there.
        var body = Body(new CilBuilder()
            .Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 2)
            .Loop(0, static code => code
                .Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 1)
                .Op(CilOperation.LoadInt32, 2).Local(CilOperation.StoreLocal, 1)
                .Local(CilOperation.LoadLocalAddress, 3).Op(CilOperation.Pop)
                .Op(CilOperation.LoadInt32, 3).Local(CilOperation.StoreArgument, 0)
                .Local(CilOperation.LoadArgumentAddress, 1).Op(CilOperation.Pop)
                .Local(CilOperation.LoadLocal, 2).Op(CilOperation.Pop))
            .Op(CilOperation.LoadInt32, 0).Return());
        var (method, loop) = Loop(body);

        var writes = new LoopWriteSummarizer(new SlotAccessReader()).Summarize(method, loop);

        Assert.Equal(["argument 0", "local 0", "local 1"], writes.Stores.Keys.Select(Name).Order());
        Assert.Equal(1, writes.Stores[(false, 0)].Count);
        Assert.Equal(2, writes.Stores[(false, 1)].Count);
        Assert.Equal(1, writes.Stores[(true, 0)].Count);
        var last = body.Instructions.ToList().FindLastIndex(static instruction =>
            instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: 1 } });
        Assert.Equal(last, writes.Stores[(false, 1)].Last);
        Assert.Contains(writes.Stores[(false, 1)].Block, loop.Blocks);
        var argument = body.Instructions.ToList().FindIndex(static instruction => instruction.Operation == CilOperation.StoreArgument);
        Assert.Equal(argument, writes.Stores[(true, 0)].Last);
        Assert.Equal(["argument 1", "local 3"], writes.Addressed.Select(Name).Order());
    }

    [Fact]
    public void TheSlotReaderSaysWhatEachInstructionReaches()
    {
        // A reader that sees each stloc as a store to argument 7 and each ldloc as the address of local 9: the summary
        // follows the reader, not the operations.
        var (method, loop) = Loop(Body(new CilBuilder()
            .Loop(0, static code => code.Local(CilOperation.LoadLocal, 3).Op(CilOperation.Pop))
            .Op(CilOperation.LoadInt32, 0).Return()));

        var writes = new LoopWriteSummarizer(new Reached()).Summarize(method, loop);

        Assert.Equal(["argument 7"], writes.Stores.Keys.Select(Name));
        Assert.Equal(["local 9"], writes.Addressed.Select(Name));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var (method, loop) = Loop(Body(new CilBuilder().Loop(0, static code => code).Op(CilOperation.LoadInt32, 0).Return()));
        var summarizer = new LoopWriteSummarizer(new SlotAccessReader());

        Assert.Throws<ArgumentNullException>(() => summarizer.Summarize(null!, loop));
        Assert.Throws<ArgumentNullException>(() => summarizer.Summarize(method, null!));
    }

    private static (LoopMethod Method, NaturalLoop Loop) Loop(CilMethodBody body)
    {
        var method = LoopFixture.Method(body);
        return (method, LoopFixture.Loop(method));
    }

    private static CilMethodBody Body(CilBuilder code) => LoopFixture.Body(code);

    private static string Name((bool IsArgument, int Index) slot) => (slot.IsArgument ? "argument " : "local ") + slot.Index;

    private sealed class Reached : ISlotAccessReader
    {
        public SlotAccess? Read(CilInstruction instruction) => instruction.Operation switch
        {
            CilOperation.StoreLocal => new SlotAccess((true, 7), SlotAccessKind.Store),
            CilOperation.LoadLocal => new SlotAccess((false, 9), SlotAccessKind.Address),
            _ => null,
        };
    }
}
