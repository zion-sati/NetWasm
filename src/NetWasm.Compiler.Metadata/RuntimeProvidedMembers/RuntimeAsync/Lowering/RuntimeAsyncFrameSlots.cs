// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// A lowered method's frame: its type (RuntimeAsyncFrame over its slots, parameters and result), the fields that lead to
// each slot from the frame, and for each suspension (numbered from 1) the slot of each value it keeps.
internal sealed record RuntimeAsyncFrameSlots(
    CliTypeIdentity Type,
    ImmutableArray<ImmutableArray<FieldInstanceModel>> Paths,
    ImmutableArray<ImmutableArray<int>> Sites)
{
    // The frame and the address of the struct that holds a slot, ready for the slot's field.
    public static ImmutableArray<CilBodyElement> Owner(CilBodyLocal frame, ImmutableArray<FieldInstanceModel> path) =>
        [Load(frame), .. path[..^1].Select(field => Op(CilOperation.LoadFieldAddress, new CilOperand.FieldInstance(field)))];
}
