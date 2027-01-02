// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

using static ArrayLoopFixtures;

public sealed class RepeatedCodeReaderTests
{
    // Block 0 is the method's entry, which nothing repeats.
    [Fact]
    public void CodeOutsideLoopsIsNotRepeated() =>
        Assert.Empty(Read(new StructuredIf(Owner(1), Code(2), Code(3))));

    [Fact]
    public void ALoopsBlocksAreItsOwnAndNotThoseOfTheLoopInsideIt()
    {
        var inner = Loop(3, 4);

        Assert.Equal([(-1, "1,2,5"), (0, "3,4")], Read(new StructuredLoop(Owner(1), true,
            new([.. Code(2).Regions, inner]), Code(5), StructuredSequence.Empty)));
        Assert.Equal([(-1, "1,2"), (0, "3,4")], Read(new StructuredLoop(Owner(1), true,
            Code(2), new([inner]), StructuredSequence.Empty)));
    }

    // What a loop's exit body holds runs once after it, or once for each turn of the loop around both.
    [Fact]
    public void ALoopsExitBodyBelongsToWhatIsAroundIt()
    {
        var left = new StructuredLoop(Owner(1), true, Code(2), StructuredSequence.Empty, Code(3));
        var tested = new StructuredPostTestLoop(Code(5), Owner(4), true, Code(6), Code(7));

        Assert.Equal([(-1, "1,2"), (-1, "4,5,6")], Read(left, tested));
        Assert.Equal([(-1, "3,8,9"), (0, "1,2")], Read(new StructuredLoop(Owner(8), true,
            new([left, .. Code(9).Regions]), StructuredSequence.Empty, StructuredSequence.Empty)));
        Assert.Equal([(-1, "7,8"), (0, "4,5,6")], Read(new StructuredLoop(Owner(8), true,
            new([tested]), StructuredSequence.Empty, StructuredSequence.Empty)));
    }

    [Fact]
    public void LoopsWithoutAConditionRepeatTheirBodies()
    {
        Assert.Equal([(-1, "1")], Read(new StructuredLoop(null, true, Code(1), StructuredSequence.Empty, StructuredSequence.Empty)));
        Assert.Equal([(-1, "1")], Read(new StructuredLabeledLoop(new(1), Code(1))));
    }

    [Fact]
    public void ConditionsAndSwitchHeadsInALoopAreRepeated() =>
        Assert.Equal([(-1, "1,2,3,4")], Read(new StructuredLabeledLoop(new(1), new(
        [
            new StructuredIf(Owner(1), Code(2), Code(3)),
            new StructuredSwitch(Owner(4), [Owner(5)], [new(2)], new(3)),
            new StructuredLoopBreak(),
        ]))));

    // A dispatcher runs its blocks in any order until one leaves for an exit.
    [Fact]
    public void ADispatcherRepeatsItsBlocksAndNotItsExits()
    {
        var dispatcher = new StructuredDispatcher(new(1),
            [new(Owner(1), new(2), new(3)), new(Owner(2), new(1), null)], [new(new(3), Code(3))]);

        Assert.Equal([(-1, "1,2")], Read(dispatcher));
        Assert.Equal([(-1, "3"), (0, "1,2")], Read(new StructuredLabeledLoop(new(1), new([dispatcher]))));
    }

    [Fact]
    public void RejectsAMissingMethod() =>
        Assert.Throws<ArgumentNullException>(() => new RepeatedCodeReader().Read(null!));

    private static IEnumerable<(int Enclosing, string Blocks)> Read(params StructuredRegion[] regions) =>
        new RepeatedCodeReader().Read(Method(regions, [.. Enumerable.Repeat((Array.Empty<int>(), Array.Empty<CilInstruction>()), 10)]))
            .Select(static code => (code.Enclosing, string.Join(',', code.Blocks.Select(static block => block.Value).Order())));
}
