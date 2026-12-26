// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class BlockFreshnessReaderTests
{
    private const int Stale = ObjectFreshnessStates.Stale;

    // A try at 0, its filter at 1 and its handler at 2.
    private static readonly CilMethodBody Filtered = Body(new CilBuilder().Return(),
        new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 1, 2, 1, null, 1));
    private readonly BlockFreshnessReader _reader = new(new ObjectFreshnessMerger());
    private readonly ObjectFreshnessStates _states = new();

    private static BasicBlock Block(int offset) => new(offset, offset, []);

    [Fact]
    public void ABlockStartsFromWhatReachedItAsAStateOfItsOwn()
    {
        _states.Blocks[0] = [4];

        var state = Assert.IsType<int[]>(_reader.Read(Filtered, _states, Block(0)));

        Assert.Equal([4], state);
        Assert.NotSame(_states.Blocks[0], state);
        Assert.Null(_reader.Read(Filtered, _states, Block(1)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AFilterAndAHandlerStartFromWhatTheProtectedRegionHeld(int block)
    {
        _states.Handlers[0] = [4, 5];
        Assert.Equal([4, 5], Assert.IsType<int[]>(_reader.Read(Filtered, _states, Block(block))));

        _states.Blocks[block] = [4, 6];
        Assert.Equal([4, Stale], Assert.IsType<int[]>(_reader.Read(Filtered, _states, Block(block))));
        Assert.Equal([4, 6], _states.Blocks[block]);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, _states, Block(0)));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(Filtered, null!, Block(0)));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(Filtered, _states, null!));
    }
}
