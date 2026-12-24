// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests.Types;

public sealed class EntryStaticAccessReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("Entries");
    private static readonly EntityKey First = new(Assembly, 0x04000001);
    private static readonly EntityKey Second = new(Assembly, 0x04000002);

    // The ldsflda; pop pairs from the body's start are its entry accesses, in order; the first other instruction ends
    // them, and a read of the same field after them is not one.
    [Fact]
    public void ThePairsAtTheBodysStartAreItsEntryAccesses()
    {
        ImmutableArray<CilInstruction> body =
        [
            Address(0, First), Pop(1), Address(2, Second), Pop(3), Load(4, First), Address(5, First), Pop(6),
        ];

        Assert.Equal([body[0], body[2]], Reader().Read(body));
    }

    // No entry accesses: a body that starts with other code, an address the body keeps, an address that ends the body,
    // and an empty body.
    [Fact]
    public void OnlyAPairFromTheFirstInstructionCounts()
    {
        Assert.Empty(Reader().Read([Load(0, First), Address(1, First), Pop(2)]));
        Assert.Empty(Reader().Read([Address(0, First), Load(1, Second)]));
        Assert.Empty(Reader().Read([Address(0, First)]));
        Assert.Empty(Reader().Read([]));
    }

    // An address the access classifier does not name an access ends the entry accesses.
    [Fact]
    public void AnAddressTheAccessClassifierRejectsEndsThem()
    {
        ImmutableArray<CilInstruction> body = [Address(0, First), Pop(1), Address(2, Second), Pop(3)];

        Assert.Empty(new EntryStaticAccessReader(new Rejecting()).Read(body));
        Assert.Equal([body[0]], Reader().Read([body[0], body[1], new(2, 3, CilOperation.LoadStaticFieldAddress, new CilOperand.Index(0)), body[3]]));
    }

    [Fact]
    public void RejectsAMissingAccessClassifier() =>
        Assert.Equal("accesses", Assert.Throws<ArgumentNullException>(() => new EntryStaticAccessReader(null!)).ParamName);

    private static EntryStaticAccessReader Reader() => new(new StaticFieldAccessClassifier());

    private static CilInstruction Address(int offset, EntityKey field) =>
        new(offset, offset + 1, CilOperation.LoadStaticFieldAddress, new CilOperand.Entity(field));

    private static CilInstruction Load(int offset, EntityKey field) =>
        new(offset, offset + 1, CilOperation.LoadStaticField, new CilOperand.Entity(field));

    private static CilInstruction Pop(int offset) => new(offset, offset + 1, CilOperation.Pop, new CilOperand.None());

    private sealed class Rejecting : IStaticFieldAccessClassifier
    {
        public bool Classify(CilInstruction instruction) => false;
    }
}
