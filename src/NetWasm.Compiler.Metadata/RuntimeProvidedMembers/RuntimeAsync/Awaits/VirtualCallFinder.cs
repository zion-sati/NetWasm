// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.RuntimeAsyncAwaits;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// A virtual or interface call whose task the await takes at once: a callvirt of a virtual method returning a Task or a
// ValueTask (not through a constrained. prefix, whose receiver is an address).
internal sealed class VirtualCallFinder : IAwaitedCallFinder
{
    public int? Find(ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity awaited)
    {
        ArgumentNullException.ThrowIfNull(awaited);
        var previous = instructions[index];
        if (previous is not
            {
                Operation: CilOperation.CallVirtual,
                Operand: CilOperand.MethodInstance { Value: { Definition.IsVirtual: true } target },
            } ||
            !target.Signature.ReturnSignatureType.Equals(awaited) || Shape(awaited) is null)
        {
            return null;
        }
        return index > 0 && instructions[index - 1].Operation == CilOperation.Constrained ? null : previous.Offset;
    }
}
