// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// A store to a local or argument, or a write through its own address, changes only that slot's waiting values, and what
// waits behind a reference if an address of the slot escapes; a write through any other address (or a call's) changes the
// waiting values of escaping slots and everything that waits in memory. Addresses and unknown values wait for nothing.
public sealed class PendingWriteFinderTests
{
    private static readonly CliTypeIdentity Pair =
        CliTypeIdentity.Named(new AssemblyIdentity("PendingWriteFinderUnitTests"), "Test", "Pair", isValueType: true);
    // Local 3 and argument 1 escape.
    private static readonly EscapingSlots Escaping = new([3], [1]);

    // local 0, local 3, argument 0, argument 1, an element, local 0's address, an unknown value, a static field, a field,
    // a value behind a reference.
    private static readonly ImmutableArray<CilInstruction?> Waiting =
    [
        I(0, CilOperation.LoadLocal, new CilOperand.Index(0)),
        I(1, CilOperation.LoadLocal, new CilOperand.Index(3)),
        I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(3, CilOperation.LoadArgument, new CilOperand.Index(1)),
        I(4, CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Pair)),
        I(5, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
        null,
        I(7, CilOperation.LoadStaticField),
        I(8, CilOperation.LoadField),
        I(9, CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair)),
    ];

    [Theory]
    [InlineData("local 0", new[] { 0 })]
    [InlineData("local 3", new[] { 1, 8, 9 })]
    [InlineData("local 7", new int[0])]
    [InlineData("argument 0", new[] { 2 })]
    [InlineData("argument 1", new[] { 3, 8, 9 })]
    [InlineData("unnamed", new[] { 1, 3, 4, 7, 8, 9 })]
    public void AWriteChangesWhatItsTargetMayReach(string target, int[] changed)
    {
        var parts = target.Split(' ');
        CilOperation[] writes = parts[0] switch
        {
            "local" => [CilOperation.LoadLocalAddress, CilOperation.StoreLocal],
            "argument" => [CilOperation.LoadArgumentAddress, CilOperation.StoreArgument],
            _ => [],
        };

        Assert.All(
            writes.Select(write => I(9, write, new CilOperand.Index(int.Parse(parts[1], CultureInfo.InvariantCulture))))
                .DefaultIfEmpty(),
            write => Assert.Equal(changed, new PendingWriteFinder().Find(Escaping, write, Waiting)));
    }

    [Fact]
    public void RequiresItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new PendingWriteFinder().Find(null!, null, Waiting));
        Assert.Throws<ArgumentNullException>(() => new PendingWriteFinder().Find(Escaping, null, null!));
    }
}
