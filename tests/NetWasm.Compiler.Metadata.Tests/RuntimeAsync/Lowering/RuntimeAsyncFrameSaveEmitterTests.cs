// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncFrameSaveEmitterTests
{
    // A slot inside a nested struct is stored through the address of the struct.
    [Fact]
    public void StoresEachSavedValueIntoItsSlot()
    {
        var frame = new CilBodyLocal(Class("Frame"));
        var value = new CilBodyLocal(Reference);
        var slots = new RuntimeAsyncFrameSlots(Class("Frame"),
            [[Field("A", Reference)], [Field("Nest", Struct("Nest")), Field("B", Integer)]], [[1, 0]]);
        var site = Site(1, 0) with { Saved = [new(Integer, 1, null), new(Reference, null, value)] };

        var elements = new RuntimeAsyncFrameSaveEmitter().Emit(site, slots, frame);

        Assert.Equal(
        [
            "LoadLocal frame", "LoadFieldAddress Nest", "LoadArgument 1", "StoreField B",
            "LoadLocal frame", "LoadLocal value", "StoreField A",
        ], Text(elements, (frame, "frame"), (value, "value")));
    }
}
