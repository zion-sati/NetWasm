// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

public sealed class ExceptionZoneIndexerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TakesTheNestedIndexWhereThereIsOne(bool nests)
    {
        var body = Body(CliValueKind.Void, 1, [], I(0, CilOperation.Return));
        var lister = new Lister();
        var nested = new Builder(nests ? new FakeZoneIndex() : null);
        var overlapping = new Builder(new FakeZoneIndex());

        var index = new ExceptionZoneIndexer(lister, nested, overlapping).Index(body);

        Assert.Same(nests ? nested.Result : overlapping.Result, index);
        Assert.Equal(lister.Zones, nested.Seen);
        Assert.Equal(nests ? 0 : 1, overlapping.Calls);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var builder = new Builder(null);
        Assert.Throws<ArgumentNullException>(() => new ExceptionZoneIndexer(null!, builder, builder));
        Assert.Throws<ArgumentNullException>(() => new ExceptionZoneIndexer(new Lister(), null!, builder));
        Assert.Throws<ArgumentNullException>(() => new ExceptionZoneIndexer(new Lister(), builder, null!));
    }

    private sealed class Lister : IExceptionZoneLister
    {
        public ImmutableArray<ExceptionZone> Zones { get; } = [new(ExceptionZoneKind.Try, 0, 1, 0, 1)];
        public ImmutableArray<ExceptionZone> List(CilMethodBody body) => Zones;
    }

    private sealed class Builder(ExceptionZoneIndex? result) : IExceptionZoneBuilder
    {
        public ExceptionZoneIndex? Result { get; } = result;
        public ImmutableArray<ExceptionZone> Seen { get; private set; }
        public int Calls { get; private set; }

        public ExceptionZoneIndex? Build(CilMethodBody body, ImmutableArray<ExceptionZone> zones)
        {
            Calls++;
            Seen = zones;
            return Result;
        }
    }
}
