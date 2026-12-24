// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Forwarding;

// The body cannot name a caller slot, so the slot keeps its value while the body runs when no address of it exists and
// nothing between the load and the call stores it. The slot's type must be the parameter's, so the body sees the value it
// would have stored, and a value constructed in place is zeroed first.
internal sealed class ForwardedArgumentFinder(
    IArgumentWriteDecider argumentWrites,
    IArgumentReplacementDecider argumentReplacements) : IForwardedArgumentFinder
{
    private readonly IArgumentWriteDecider _argumentWrites = argumentWrites ?? throw new ArgumentNullException(nameof(argumentWrites));
    private readonly IArgumentReplacementDecider _argumentReplacements = argumentReplacements ?? throw new ArgumentNullException(nameof(argumentReplacements));

    public ImmutableDictionary<int, CilInstruction> Find(
        InliningCaller caller, int call, ManagedInliningPlan plan, bool isReceiverBound, int? instance)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(plan);
        var body = caller.Body;
        var producers = caller.Producers;
        var instruction = body.Instructions[call];
        var parameters = plan.Method.GetArgumentTypes();
        // newobj's instance is not on the stack.
        var first = instruction.Operation == CilOperation.NewObject ? 1 : 0;
        if (!producers.Stacks.TryGetValue(instruction.Offset, out var stack) ||
            stack.Length < parameters.Length - first)
        {
            return ImmutableDictionary<int, CilInstruction>.Empty;
        }
        var bottom = stack.Length - (parameters.Length - first);
        var callerArguments = caller.Method.GetArgumentTypes();
        var forwarded = ImmutableDictionary.CreateBuilder<int, CilInstruction>();
        for (var parameter = isReceiverBound ? Math.Max(first, 1) : first; parameter < parameters.Length; parameter++)
        {
            var source = producers.Find(call, bottom + parameter - first);
            // A local's or argument's address never changes, so a byref
            // parameter the body neither replaces nor takes the address of is
            // the caller's address, as a receiver is.
            if (source is { } addressProducer &&
                body.Instructions[addressProducer] is
                {
                    Operation: CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress,
                    Operand: CilOperand.Index addressed,
                } address &&
                !_argumentWrites.IsWritten(plan.Body, parameter) &&
                parameters[parameter] is { Shape: CliTypeShape.ManagedByReference, ElementType: { } element } &&
                element.Equals(address.Operation == CilOperation.LoadArgumentAddress
                    ? callerArguments[addressed.Value]
                    : body.LocalSignatureTypes.ElementAtOrDefault(addressed.Value)))
            {
                forwarded.Add(parameter, address);
                continue;
            }
            if (_argumentReplacements.IsReplaced(plan.Body, parameter) ||
                source is not { } producer ||
                body.Instructions[producer] is not
                { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument, Operand: CilOperand.Index slot } load)
            {
                continue;
            }
            var isArgument = load.Operation == CilOperation.LoadArgument;
            var stored = isArgument ? CilOperation.StoreArgument : CilOperation.StoreLocal;
            if ((isArgument ? callerArguments[slot.Value] : body.LocalSignatureTypes[slot.Value]).Equals(parameters[parameter]) &&
                !caller.Exposed.Contains((isArgument, slot.Value)) &&
                !(!isArgument && instance == slot.Value) &&
                !body.Instructions[(producer + 1)..call].Any(between =>
                    between.Operation == stored && between.Operand is CilOperand.Index { Value: var target } &&
                    target == slot.Value))
            {
                forwarded.Add(parameter, load);
            }
        }
        return forwarded.ToImmutable();
    }
}
