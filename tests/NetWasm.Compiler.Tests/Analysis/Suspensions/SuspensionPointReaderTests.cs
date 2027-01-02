// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Suspensions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.Suspensions;

using static ConstantRewriteTestSupport;

public sealed class SuspensionPointReaderTests
{
    private readonly SuspensionPointReader _reader = new(new Code());

    // An iterator stores the value it yields, then the number of the place it goes on from.
    [Fact]
    public void ReadsAnIteratorsStatesWithTheCodeOfItsYieldedValues()
    {
        var body = Body(
            Constant(0, -1), Store(1, "<>1__state"),
            Constant(2, 7), Store(3, "<>2__current"),
            Constant(4, 1), Store(5, "<>1__state"),
            Constant(6, -1), Store(7, "<>1__state"),
            Constant(8, 9), Store(9, "_other"), Instruction(10, CilOperation.Return));

        Assert.Equal([new(1, "before 3", "")], _reader.Read(body, new Names()));
    }

    // The states of an iterator that does not wait: it runs, it ended, or it is async and has not started.
    [Theory]
    [InlineData(0, true)]
    [InlineData(-1, false)]
    [InlineData(-2, false)]
    [InlineData(-3, false)]
    [InlineData(-4, true)]
    public void ReadsOnlyStatesACallWaitsIn(int state, bool waits) =>
        Assert.Equal(waits ? [new(state, "", "")] : [], _reader.Read(Body(Constant(0, state), Store(1, "<>1__state")), new Names()));

    // A field of a class that is not generic is named by its definition.
    [Fact]
    public void ReadsAFieldByItsDefinition() =>
        Assert.Equal([new(1, "", "")], _reader.Read(
            Body(Constant(0, 1), Instruction(1, CilOperation.StoreField, new CilOperand.Entity(new(Assembly, 0x04000009)))), new Names()));

    [Fact]
    public void ReadsTheAwaitsOfALoweredMethod()
    {
        var point = new SuspensionPoint(1, "Call Fetch", "Frame: ");

        Assert.Equal([point], _reader.Read(Body(Instruction(0, CilOperation.Return)) with { SuspensionPoints = [point] }, new Names()));
    }

    [Fact]
    public void RequiresABodyAndACodeReader()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, new Names()));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(Body(), null!));
        Assert.Throws<ArgumentNullException>(() => new SuspensionPointReader(null!));
    }

    private static CilMethodBody Body(params CilInstruction[] instructions) => new(Method(1).Definition, 4, [], [.. instructions]);

    private static CilInstruction Constant(int offset, int value) => Instruction(offset, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Store(int offset, string name)
    {
        var type = SoleAllocatedTypeFixtures.Named("Items");
        return Instruction(offset, CilOperation.StoreField, new CilOperand.FieldInstance(new(
            new(new(Assembly, 0x04000001), new(Assembly, 0x02000001), name, CliValueKind.I4, false), type, CliTypeIdentity.FromStackKind(CliValueKind.I4))));
    }

    private sealed class Names : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key)
        {
            Assert.Equal(0x04000009, key.MetadataToken);
            return new(key, new(key.Assembly, 0x02000001), "<>1__state", CliValueKind.I4, false);
        }
    }

    private sealed class Code : IPrecedingCodeReader
    {
        public string Read(CilMethodBody body, int index) => $"before {index}";
    }
}
