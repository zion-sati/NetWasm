// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.CallReplacements;

internal sealed class ReplacedCallReader(IRawCilInstructionReader instructions) : IReplacedCallReader
{
    private readonly IRawCilInstructionReader _instructions = instructions ??
        throw new ArgumentNullException(nameof(instructions));
    // A method with several replaced calls is read once.
    private readonly ConcurrentDictionary<CallReplacementMethodDefinition, IReadOnlyDictionary<int, ReplacedCall>> _calls = new();

    public ReplacedCall? Read(CallReplacementMethodDefinition caller, int offset) =>
        _calls.GetOrAdd(caller, ReadCalls).TryGetValue(offset, out var call) ? call : null;

    private IReadOnlyDictionary<int, ReplacedCall> ReadCalls(CallReplacementMethodDefinition caller)
    {
        var address = caller.Assembly.Reader.GetMethodDefinition(caller.Handle).RelativeVirtualAddress;
        return _instructions.Read(caller.Assembly.PortableExecutableReader.GetMethodBody(address).GetILContent().AsSpan())
            .Where(instruction => instruction.OpCode == OpCodes.Call || instruction.OpCode == OpCodes.Newobj)
            .ToDictionary(instruction => instruction.Offset,
                instruction => new ReplacedCall(instruction.Token!.Value, instruction.OpCode == OpCodes.Newobj));
    }
}
