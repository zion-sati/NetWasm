// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// Any instruction that leaves the task, for a leaf await.
internal sealed class AwaitedTaskFinder : IAwaitedCallFinder
{
    public int? Find(ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity awaited)
    {
        ArgumentNullException.ThrowIfNull(awaited);
        return instructions[index].Offset;
    }
}
