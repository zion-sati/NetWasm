// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

// What the versioner does with the loops its finder finds: a counter for each copy, what its writer writes in place of
// the jump into each loop, and the other ways in retargeted to it.
public sealed class ByRefVersionSpliceTests
{
    [Fact]
    public void PutsWhatIsWrittenInPlaceOfTheJumpWithACounterForTheCopy()
    {
        var code = Loop().SetItem(18, I(CilOperation.LoadLocal, 0) with { Offset = 18, NextOffset = 19 });
        var body = Body(code) with { MaxStack = 1 };
        var writer = new Writer();

        var versioned = Versioner(new Finder(new ByRefCandidate(3, 15, 17, Counted(code), [17], [], [])), writer).Rewrite(body);

        Assert.Equal((2, "18"), (writer.CopyCounter, writer.Live));
        Assert.Equal(3, versioned.Locals.Length);
        Assert.Equal(3, versioned.LocalSignatureTypes.Length);
        Assert.Equal(7, versioned.MaxStack);
        var written = Assert.Single(versioned.Instructions, static instruction => instruction.Operation == CilOperation.Break);
        // The other way in runs what was written too.
        Assert.Contains(versioned.Instructions, instruction =>
            instruction.Operation == CilOperation.BranchIfLessThanSigned && instruction.Operand is CilOperand.BranchTarget { Offset: var target } &&
            target == written.Offset);
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("a protected region")]
    [InlineData("no element reference")]
    [InlineData("no loop")]
    public void LeavesABodyItHasNothingToDoWith(string shape)
    {
        var body = Body(shape == "no element reference" ? Loop(I(CilOperation.LoadArgument, 0)) : Loop());
        if (shape == "a protected region") body = body with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] };
        var finder = new Finder(shape == "no loop" ? [] : [new(3, 15, 17, Counted(body.Instructions), [], [], [])]);

        Assert.Same(body, Versioner(finder, new Writer(), shape != "disabled").Rewrite(body));
        Assert.Equal(shape == "no loop" ? 1 : 0, finder.Calls);
    }

    [Fact]
    public void RequiresItsCollaboratorsAndBody()
    {
        Assert.Throws<ArgumentNullException>(() => new ByRefLoopVersioner(null!, new Finder(), new Writer(), new ByRefLoopExitFinder(), new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new ByRefLoopVersioner(new Intrinsics(), null!, new Writer(), new ByRefLoopExitFinder(), new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new ByRefLoopVersioner(new Intrinsics(), new Finder(), null!, new ByRefLoopExitFinder(), new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new ByRefLoopVersioner(new Intrinsics(), new Finder(), new Writer(), null!, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new ByRefLoopVersioner(new Intrinsics(), new Finder(), new Writer(), new ByRefLoopExitFinder(), null!, true));
        Assert.Throws<ArgumentNullException>(() => Versioner(new Finder(), new Writer()).Rewrite(null!));
    }

    private static ByRefLoopVersioner Versioner(Finder finder, Writer writer, bool enabled = true) =>
        new(new Intrinsics(), finder, writer, new ByRefLoopExitFinder(), new CilSlotLivenessAnalyzer(new SlotAccessReader()), enabled);

    private sealed class Finder(params ByRefCandidate[] candidates) : IByRefCandidateFinder
    {
        public int Calls { get; private set; }

        public List<ByRefCandidate> Find(CilMethodBody body, Dictionary<int, int> indices, HashSet<int> targets)
        {
            Calls++;
            return [.. candidates];
        }
    }

    private sealed class Writer : IByRefVersionWriter
    {
        public int CopyCounter { get; private set; }
        public string Live { get; private set; } = string.Empty;

        public List<CilInstruction> Write(
            CilMethodBody body, ByRefCandidate candidate, int copyCounter, HashSet<int> live, Dictionary<int, int> indices,
            HashSet<int> targets)
        {
            CopyCounter = copyCounter;
            Live = string.Join(",", live);
            return [I(CilOperation.Break)];
        }
    }
}
