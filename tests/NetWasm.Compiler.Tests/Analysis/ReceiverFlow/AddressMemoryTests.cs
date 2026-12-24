// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class AddressMemoryTests
{
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly AddressMemory Frames = new(CliTypeIdentity.Named(new("Flow"), "Fixtures", "Frame", true));
    private static readonly AddressMemory StringLocal = new(String, new FlowNodeKey(FlowNodeKind.Local, "M", 0));

    // A load through memory reads its location, and through a by-reference variable also what the locations assigned to
    // it hold; memory without a location (a struct's or a number's) has no node to read. A join's variable names its
    // block and entry slot.
    [Fact]
    public void AMemorysReadsAreItsLocationAndAVariablesReadNode()
    {
        var write = new FlowNodeKey(FlowNodeKind.ReferentWrite, "M", 0);
        var read = new FlowNodeKey(FlowNodeKind.ReferentRead, "M", 0);

        Assert.Empty(Frames.Reads);
        Assert.Equal([StringLocal.Location!.Value], StringLocal.Reads);
        Assert.Equal([read, write], new AddressMemory(String, write, read).Reads);
        Assert.Equal((AddressVariableKind.Join, 2, 1), new AddressVariable(AddressVariableKind.Join, 2, 1) is var (kind, block, slot)
            ? (kind, block, slot) : default);
    }
}
