// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class ParameterTypeTableWriterTests
{
    private readonly ManagedStaticDataBuildState _state = new() { Space = new(101) };
    private readonly List<DataSegment> _segments = [];

    [Fact]
    public void NoParametersNeedNoTable()
    {
        Assert.Equal(0, Writer().Write([], _segments));

        Assert.Equal(101, _state.Space.Next);
        Assert.Empty(_segments);
    }

    [Fact]
    public void ATableHoldsEachParametersTypeId()
    {
        Assert.Equal(104, Writer().Write([DescriptorShapes.Integer, DescriptorShapes.Owner], _segments));

        Assert.Equal(112, _state.Space.Next);
        var segment = Assert.Single(_segments);
        Assert.Equal(104, segment.Address);
        Assert.Equal([2, 0, 0, 0, 1, 0, 0, 0], segment.Data);
    }

    [Fact]
    public void SegmentsAreRequired() => Assert.Throws<ArgumentNullException>(() => Writer().Write([], null!));

    private ParameterTypeTableWriter Writer() => new(new DescriptorShapes.TypeIds(), new StaticDataAllocator(_state.Space));
}
