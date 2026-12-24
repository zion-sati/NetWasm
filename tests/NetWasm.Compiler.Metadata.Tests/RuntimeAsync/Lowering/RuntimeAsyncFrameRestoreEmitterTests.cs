// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncFrameRestoreEmitterTests
{
    // A reference slot is nulled and a struct slot cleared; a scalar keeps what it holds.
    [Fact]
    public void LoadsEachSavedValueAndLetsGoOfWhatCanHoldAReference()
    {
        var frame = new CilBodyLocal(Class("Frame"));
        var structure = new CilBodyLocal(Struct("Nest"));
        var number = new CilBodyLocal(Integer);
        var slots = new RuntimeAsyncFrameSlots(Class("Frame"),
            [[Field("R", Reference)], [Field("S", Struct("Nest"))], [Field("I", Integer)]], [[0, 1, 2]]);
        var site = Site(1, 0) with
        {
            Saved = [new(Reference, 0, null), new(Struct("Nest"), null, structure), new(Integer, null, number)],
        };

        var elements = new RuntimeAsyncFrameRestoreEmitter().Emit(site, slots, frame);

        Assert.Equal(
        [
            "LoadLocal frame", "LoadField R", "StoreArgument 0", "LoadLocal frame", "LoadNull", "StoreField R",
            "LoadLocal frame", "LoadField S", "StoreLocal structure",
            "LoadLocal frame", "LoadFieldAddress S", "InitializeObject Sample.Nest",
            "LoadLocal frame", "LoadField I", "StoreLocal number",
        ], Text(elements, (frame, "frame"), (structure, "structure"), (number, "number")));
    }
}
