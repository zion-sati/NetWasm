// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.GuardedIndexes;

public sealed class HeldSlotsReaderTests
{
    private static HeldSlots Read(GuardedIndexFixture code) => GuardedIndexFixture.Slots().Read(code.Flow);

    // The slot a value came from, asked where the pop takes it.
    [Theory]
    [InlineData("ldloc i\nuse: pop\nret", "i")]
    [InlineData("ldarg 1\nuse: pop\nret", "argument")]
    [InlineData("ldloc i\nldc 1\nstloc i\nuse: pop\nret", null)]
    [InlineData("ldc 1\nstloc i\nldloc i\nuse: pop\nldc 1\nstloc i\nret", "i")]
    [InlineData("ldc 1\nstloc i\nldloc i\nuse: pop\nret", "i")]
    [InlineData("ldloc i\nldc 1\nstloc len\nuse: pop\nret", "i")]
    [InlineData("ldloca i\npop\nldloc i\nuse: pop\nret", null)]
    [InlineData("ldc 1\nuse: pop\nret", null)]
    // In another block a store might come between.
    [InlineData("ldloc i\nldarg 1\nbrtrue use\nuse: pop\nret", null)]
    // Two producers, by path.
    [InlineData("ldarg 1\nbrtrue other\nldloc i\nbr use\nother: ldloc len\nuse: pop\nret", null)]
    public void AValueIsItsSlotsWhileTheSlotHoldsIt(string text, string? expected)
    {
        var code = new GuardedIndexFixture(text);
        var held = Read(code);
        (bool, int)? slot = expected switch { null => null, "argument" => (true, 1), _ => GuardedIndexFixture.Local(expected) };

        Assert.Equal(slot, new HeldSlotResolver().Resolve(held, held.Producer(code["use"], 0), code["use"]));
    }

    [Fact]
    public void NeedsItsCollaborators()
    {
        var (origins, stores, addressTaken) = (new StackValueOriginAnalysis(), new StoredSlotReader(new SlotAccessReader()), new AddressTakenVariableFinder());
        Assert.Throws<ArgumentNullException>(() => new HeldSlotsReader(null!, stores, addressTaken));
        Assert.Throws<ArgumentNullException>(() => new HeldSlotsReader(origins, null!, addressTaken));
        Assert.Throws<ArgumentNullException>(() => new HeldSlotsReader(origins, stores, null!));
        Assert.Throws<ArgumentNullException>(() => GuardedIndexFixture.Slots().Read(null!));
        Assert.Throws<ArgumentNullException>(() => new HeldSlotResolver().Resolve(null!, 0, 0));
    }
}
