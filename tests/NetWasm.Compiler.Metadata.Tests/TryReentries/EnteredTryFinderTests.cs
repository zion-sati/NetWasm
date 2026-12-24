// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class EnteredTryFinderTests
{
    private static readonly IReadOnlyDictionary<int, TryReentry> None = new Dictionary<int, TryReentry>();

    private readonly EnteredTryFinder _finder = new();

    // Tries over 1-2, 1-4 and 1-6: a branch to 1 enters the outermost it is outside.
    [Theory]
    [InlineData(8, 6)]
    [InlineData(5, 4)]
    [InlineData(3, 2)]
    [InlineData(1, null)]
    public void ABranchEntersTheOutermostTryAtItsTargetThatItIsOutside(int offset, int? end)
    {
        var entered = _finder.Find([At(offset, CilOperation.Branch, 1)],
            [Catch(1, 1, 9, 1), Catch(1, 5, 9, 1), Catch(1, 3, 9, 1), Catch(1, 3, 10, 1)], None);

        Assert.Equal(end is { } tryEnd ? [Try(1, tryEnd)] : [], entered);
    }

    [Fact]
    public void ALeaveAnotherOperandAndABranchElsewhereEnterNone() =>
        Assert.Empty(_finder.Find(
            [At(5, CilOperation.Leave, 1), At(6, CilOperation.Nop), At(7, CilOperation.Branch, 2)], ReenteringRegions, None));

    // The dispatch of the outer try goes to the start of the try nested in it, which needs its own entry point.
    [Fact]
    public void AReenteredTryAndTheTryItsDispatchEntersAreEntered()
    {
        var reentries = new Dictionary<int, TryReentry> { [6] = new(Try(0, 5), 2), [7] = new(Try(0, 5), 1) };

        Assert.Equal([Try(0, 5), Try(2, 4)],
            _finder.Find([At(0, CilOperation.Nop)], [Finally(2, 2, 4, 1), Catch(0, 5, 5, 3)], reentries).OrderBy(zone => zone.Start));
    }
}
