// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.GuardedIndexes;

public sealed class ArrayLengthLocalFinderTests
{
    private static string Find(string text, params (string, string, string, string)[] regions)
    {
        var code = new GuardedIndexFixture(text, regions);
        return string.Join(" ", new ArrayLengthLocalFinder(new HeldSlotResolver()).Find(code.Flow, GuardedIndexFixture.Slots().Read(code.Flow), code.Dominators)
            .Select(found => $"{found.Key} of {(found.Value.Array.IsArgument ? "argument" : "local")} {found.Value.Array.Index} at {code.Name(found.Value.LengthRead)}"));
    }

    [Theory]
    [InlineData("ldarg 0\nread: ldlen\nconv\nstloc len\nret", "2 of argument 0 at read")]
    [InlineData("ldarg 0\nstloc a\nldloc a\nread: ldlen\nconv\nstloc len\nret", "2 of local 0 at read")]
    [InlineData("ldarg 0\nstloc a\nldarg 1\nbrtrue on\non: ldloc a\nread: ldlen\nconv\nstloc len\nret", "2 of local 0 at read")]
    // The array stored after the read, in its block or a later one, or only on one of the paths to it.
    [InlineData("ldloc a\nread: ldlen\nconv\nstloc len\nldarg 0\nstloc a\nret", "")]
    [InlineData("ldloc a\nread: ldlen\nconv\nstloc len\nldarg 1\nbrtrue on\non: ldarg 0\nstloc a\nret", "")]
    [InlineData("ldarg 1\nbrtrue on\nldarg 0\nstloc a\non: ldloc a\nread: ldlen\nconv\nstloc len\nret", "")]
    // Another store to the length, an exposed length, a byte, an argument, and values that are no converted length.
    [InlineData("ldarg 0\nread: ldlen\nconv\nstloc len\nldc 1\nstloc len\nret", "")]
    [InlineData("ldarg 0\nread: ldlen\nconv\nstloc len\nldloca len\npop\nret", "")]
    [InlineData("ldarg 0\nread: ldlen\nconv\nstloc n\nret", "")]
    [InlineData("ldarg 0\nread: ldlen\nconv\nstarg 1\nret", "")]
    [InlineData("ldc 3\nstloc len\nret", "")]
    [InlineData("ldarg 1\nconv\nstloc len\nret", "")]
    [InlineData("ldarg 1\nbrtrue other\nldc 1\nbr on\nother: ldc 2\non: stloc len\nret", "")]
    [InlineData("ldarg 1\nbrtrue other\nldc 1\nbr on\nother: ldc 2\non: conv\nstloc len\nret", "")]
    // Read in one block and stored in another, which a path may miss.
    [InlineData("ldarg 0\nread: ldlen\nconv\nldarg 1\nbrtrue keep\npop\nbr on\nkeep: stloc len\non: ret", "")]
    [InlineData("ldloca a\npop\nldloc a\nread: ldlen\nconv\nstloc len\nret", "")]
    public void ALocalStoredOnceWithALengthHoldsIt(string text, string expected) => Assert.Equal(expected, Find(text));

    [Fact]
    public void AMethodWithAHandlerHasNone() => Assert.Equal("", Find(
        "start: ldarg 0\nread: ldlen\nconv\nstloc len\nleave out\nhandler: endfinally\nout: ret", ("start", "handler", "handler", "out")));

    [Fact]
    public void NeedsItsArguments()
    {
        var code = new GuardedIndexFixture("ret");
        Assert.Throws<ArgumentNullException>(() => new ArrayLengthLocalFinder(null!));
        var held = GuardedIndexFixture.Slots().Read(code.Flow);
        Assert.Throws<ArgumentNullException>(() => new ArrayLengthLocalFinder(new HeldSlotResolver()).Find(null!, held, code.Dominators));
        Assert.Throws<ArgumentNullException>(() => new ArrayLengthLocalFinder(new HeldSlotResolver()).Find(code.Flow, null!, code.Dominators));
        Assert.Throws<ArgumentNullException>(() => new ArrayLengthLocalFinder(new HeldSlotResolver()).Find(code.Flow, held, null!));
    }
}
