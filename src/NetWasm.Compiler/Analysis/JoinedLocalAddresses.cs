// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The ldloca or ldarga whose address an instruction takes in a stack slot, pushed before a join that every path into
// the instruction passes, when the instruction is the only one that takes it (StackValueOrigins.SoleProducer): what a
// walk back through the instruction's own block (StackSlotProducers) cannot reach, as when an inlined callee's arms or
// a conditional argument come between the address and the call or store. A local's or argument's address is the same
// on every path, so a pass can read it where the instruction takes it. The body's origins are analyzed once, at the
// first address asked for that way, and never for a body that takes no address.
internal sealed class JoinedLocalAddresses(
    CilMethodBody body,
    IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> stacks,
    IMethodBodyValueOriginAnalysis origins) : IJoinedLocalAddresses
{
    private readonly CilMethodBody _body = body ?? throw new ArgumentNullException(nameof(body));
    private readonly IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> _stacks =
        stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IMethodBodyValueOriginAnalysis _origins =
        origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly bool _takesAddresses = body.Instructions.Any(IsAddress);
    private StackValueOrigins? _analyzed;

    public int? Producer(int consumer, int slot) =>
        _takesAddresses &&
        _stacks.TryGetValue(_body.Instructions[consumer].Offset, out var stack) &&
        (uint)slot < (uint)stack.Length && stack[slot] == CliValueKind.ManagedAddress &&
        (_analyzed ??= _origins.Analyze(_body)).SoleProducer(consumer, slot) is { } producer &&
        IsAddress(_body.Instructions[producer])
            ? producer
            : null;

    private static bool IsAddress(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress;
}
