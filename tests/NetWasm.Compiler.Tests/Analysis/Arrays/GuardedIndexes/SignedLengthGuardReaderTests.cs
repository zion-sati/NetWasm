// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.GuardedIndexes;

public sealed class SignedLengthGuardReaderTests
{
    private static SignedLengthGuardReader Reader(IHeldSlotsReader? slots = null)
    {
        var held = new HeldSlotResolver();
        return new(slots ?? GuardedIndexFixture.Slots(), held, new ArrayLengthLocalFinder(held), new LengthBoundReader(held), GuardedIndexFixture.Dominance());
    }

    private static string Read(string text)
    {
        var code = new GuardedIndexFixture(text);
        return string.Join(" ", Reader().Read(code.Flow, code.Reached).Select(guard =>
            $"{(guard.Guard.Successor == code.Block("yes") ? "yes" : "no")} {guard.Guard.Bound.Index}+{guard.Guard.Bound.Lookahead}<{guard.Guard.Bound.Array} index {guard.IndexFromTop}"));
    }

    private const string Length = "ldarg 0\nldlen\nconv\nstloc len\n";
    private const string Ends = "\nno: ret\nyes: ret";

    // Each branch bounds its index on the edge where it is below the length, whichever comes first.
    [Theory]
    [InlineData("ldarg 1\nldarg 0\nldlen\nconv\nblt yes", "yes (True, 1)+0<(True, 0) index 1")]
    [InlineData("ldarg 1\nldarg 0\nldlen\nconv\nbge yes", "no (True, 1)+0<(True, 0) index 1")]
    [InlineData("ldarg 0\nldlen\nconv\nldarg 1\nbgt yes", "yes (True, 1)+0<(True, 0) index 0")]
    [InlineData("ldarg 0\nldlen\nconv\nldarg 1\nble yes", "no (True, 1)+0<(True, 0) index 0")]
    [InlineData("ldarg 1\nldarg 0\nldlen\nconv\nldc 3\nsub\nblt yes", "yes (True, 1)+3<(True, 0) index 1")]
    [InlineData(Length + "ldarg 1\nldloc len\nldc 0\nsub\nblt yes", "yes (True, 1)+0<(True, 0) index 1")]
    [InlineData(Length + "ldarg 1\nbrtrue on\non: ldarg 1\nldloc len\nldc 3\nsub\nblt yes", "yes (True, 1)+3<(True, 0) index 1")]
    // No signed guard, both edges to one block, or operands that are no slot and length.
    [InlineData("ldarg 1\nldarg 0\nldlen\nconv\nbltun yes", "")]
    // Below a length less a constant, which may be negative: compared as unsigned that is above almost every index.
    [InlineData("ldarg 1\nldarg 0\nldlen\nconv\nldc 3\nsub\nbltun yes", "")]
    // A wider counter against the length widened to it, and a counter converted on the way, are other values.
    [InlineData("ldloc w\nldarg 0\nldlen\nconv8\nblt yes", "")]
    [InlineData("ldarg 1\nconv8\nconv\nldarg 0\nldlen\nconv\nblt yes", "")]
    [InlineData("ldarg 1\nldarg 0\nldlen\nconv\nblt no", "")]
    [InlineData("ldarg 0\nldlen\npop\nldc 1\nldarg 0\nldlen\nconv\nblt yes", "")]
    [InlineData("ldarg 0\nldlen\npop\nldarg 1\nldc 5\nblt yes", "")]
    [InlineData("ldarg 0\nldlen\npop\nldarg 1\nldloc len\nblt yes", "")]
    [InlineData("ldarg 0\nldlen\npop\nldarg 1\nldarg 1\nblt yes", "")]
    [InlineData("ldarg 0\nldlen\npop\nldarg 1\nldarg 1\nconv\nblt yes", "")]
    [InlineData("ldarg 1\nldarg 0\nldlen\nconv\nldc -1\nsub\nblt yes", "")]
    [InlineData("ldarg 1\nldarg 0\nldlen\nconv\nldarg 1\nsub\nblt yes", "")]
    // The array, or the index, stored between its load and the guard.
    [InlineData("ldarg 1\nldarg 0\nldlen\nconv\nldloc a\nstarg 0\nblt yes", "")]
    [InlineData("ldarg 1\nldarg 0\nldlen\nconv\nldc 1\nstarg 1\nblt yes", "")]
    // A length read only on one path to the guard.
    [InlineData("ldarg 1\nbrtrue on\n" + Length + "on: ldarg 1\nldloc len\nblt yes", "")]
    public void ABranchBelowALengthIsAGuard(string text, string expected) => Assert.Equal(expected, Read(text + Ends));

    // A guard ahead of the read in the read's own block, around a loop.
    [Fact]
    public void ALengthReadAfterTheGuardDoesNotCount() =>
        Assert.Equal("", Read("again: ldarg 1\nldloc len\nldarg 0\nldlen\nconv\nstloc len\nblt yes\nno: br again\nyes: ret"));

    [Theory]
    [InlineData("ldarg 0\nldlen\npop\nret")]
    [InlineData("ldarg 1\nldc 5\nblt yes\nyes: ret")]
    public void AMethodWithoutBothIsNotReadFurther(string text)
    {
        var code = new GuardedIndexFixture(text);
        Assert.Empty(Reader(new Unused()).Read(code.Flow, code.Reached));
    }

    [Fact]
    public void NeedsItsCollaborators()
    {
        var (slots, held, dominance) = (GuardedIndexFixture.Slots(), new HeldSlotResolver(), GuardedIndexFixture.Dominance());
        var (lengths, bounds) = (new ArrayLengthLocalFinder(held), new LengthBoundReader(held));
        Assert.Throws<ArgumentNullException>(() => new SignedLengthGuardReader(null!, held, lengths, bounds, dominance));
        Assert.Throws<ArgumentNullException>(() => new SignedLengthGuardReader(slots, null!, lengths, bounds, dominance));
        Assert.Throws<ArgumentNullException>(() => new SignedLengthGuardReader(slots, held, null!, bounds, dominance));
        Assert.Throws<ArgumentNullException>(() => new SignedLengthGuardReader(slots, held, lengths, null!, dominance));
        Assert.Throws<ArgumentNullException>(() => new SignedLengthGuardReader(slots, held, lengths, bounds, null!));
        Assert.Throws<ArgumentNullException>(() => new LengthBoundReader(null!));
        var code = new GuardedIndexFixture("ret");
        var read = slots.Read(code.Flow);
        var none = new Dictionary<int, ArrayLengthLocal>();
        Assert.Throws<ArgumentNullException>(() => bounds.Read(null!, none, code.Dominators, 0, 0));
        Assert.Throws<ArgumentNullException>(() => bounds.Read(read, null!, code.Dominators, 0, 0));
        Assert.Throws<ArgumentNullException>(() => bounds.Read(read, none, null!, 0, 0));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, []));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(new GuardedIndexFixture("ret").Flow, null!));
    }

    private sealed class Unused : IHeldSlotsReader
    {
        public HeldSlots Read(ValidatedControlFlowGraph controlFlow) => throw new InvalidOperationException();
    }
}
