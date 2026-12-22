// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// A statically bound call of a runtime-async method whose task the await takes at once.
internal sealed class DirectCallFinder : IAwaitedCallFinder
{
    public int? Find(ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity awaited)
    {
        ArgumentNullException.ThrowIfNull(awaited);
        var previous = instructions[index];
        return previous is { Operand: CilOperand.MethodInstance { Value: var target } } &&
            (previous.Operation == CilOperation.Call ||
                previous.Operation == CilOperation.CallVirtual && !target.Definition.IsVirtual) &&
            target.Definition.IsRuntimeAsync && target.Signature.ReturnSignatureType.Equals(awaited)
                ? previous.Offset
                : null;
    }
}
