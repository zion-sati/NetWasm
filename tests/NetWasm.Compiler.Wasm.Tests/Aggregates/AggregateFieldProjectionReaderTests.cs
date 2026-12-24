// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.Aggregates;

public sealed class AggregateFieldProjectionReaderTests
{
    private static AggregateFieldProjectionReader Reader(AggregateFixture fixture) => new(fixture, fixture, fixture, fixture);

    [Fact]
    public void ReadsAWholeIntOrLongOfTheAggregate()
    {
        var fixture = new AggregateFixture();

        Assert.Equal(new(4, 4, CliValueKind.I4), Reader(fixture).Read(Aggregate, Instance(CliValueKind.I4)));
        Assert.Equal(new(4, 4, CliValueKind.I4),
            Reader(fixture).Read(Aggregate, new CilOperand.Entity(fixture.Definition.Key)));
        fixture.Layout = new(0) { Size = 8 };
        Assert.Equal(new(0, 8, CliValueKind.I8), Reader(fixture).Read(Aggregate, Instance(CliValueKind.I8)));
    }

    [Fact]
    public void ReadsNoFieldThatIsNotAnInstanceFieldOfTheAggregate()
    {
        var fixture = new AggregateFixture();

        Assert.Null(Reader(fixture).Read(Aggregate, Instance(CliValueKind.I4, isStatic: true)));
        Assert.Null(Reader(fixture).Read(Aggregate, Instance(CliValueKind.I4, declaring: IntType)));
        Assert.Null(Reader(fixture).Read(Aggregate, new CilOperand.None()));
        fixture.Definition = Field(TypeKey, CliValueKind.I4, true);
        Assert.Null(Reader(fixture).Read(Aggregate, new CilOperand.Entity(fixture.Definition.Key)));
        fixture.Definition = Field(new(new("aggregate-actor-tests"), 0x02000009), CliValueKind.I4, false);
        Assert.Null(Reader(fixture).Read(Aggregate, new CilOperand.Entity(fixture.Definition.Key)));
        var generic = CliTypeIdentity.GenericInstantiation(Aggregate, [IntType]);
        Assert.Null(Reader(new AggregateFixture()).Read(generic, new CilOperand.Entity(fixture.Definition.Key)));
    }

    [Theory]
    [InlineData(CliValueKind.F4, 0, 4)]
    [InlineData(CliValueKind.I4, 0, 2)]
    [InlineData(CliValueKind.I8, 0, 4)]
    [InlineData(CliValueKind.I4, 2, 4)]
    [InlineData(CliValueKind.I4, -4, 4)]
    [InlineData(CliValueKind.I4, 8, 4)]
    public void ReadsNothingElse(CliValueKind kind, int offset, int size)
    {
        var fixture = new AggregateFixture { Layout = new(offset) { Size = size } };

        Assert.Null(Reader(fixture).Read(Aggregate, Instance(kind)));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var f = new AggregateFixture();
        Assert.Throws<ArgumentNullException>(() => new AggregateFieldProjectionReader(null!, f, f, f));
        Assert.Throws<ArgumentNullException>(() => new AggregateFieldProjectionReader(f, null!, f, f));
        Assert.Throws<ArgumentNullException>(() => new AggregateFieldProjectionReader(f, f, null!, f));
        Assert.Throws<ArgumentNullException>(() => new AggregateFieldProjectionReader(f, f, f, null!));
    }
}
