// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

// `Take(pair, a ? b : c)` loads the pair before it branches, so the pair waits in memory for the block with the call. Once the
// chosen value is in a local, what comes right before the call is a push of it, and the pair's load can go ahead of that. A
// cached lambda, `a ?? b` and `x?.M()` branch the same way, and `Take(pair, out value, Make())` calls while the pair waits. The
// address of `value` is no work to do again, so it is pushed after the call instead, and no local holds it.
internal sealed class ComputedArgumentKeeper(
    INonFallthroughEntryFinder entries, IMovableStructLoadFinder structs, ILastPushFinder pushes) : IComputedArgumentKeeper
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IMovableStructLoadFinder _structs = structs ?? throw new ArgumentNullException(nameof(structs));
    private readonly ILastPushFinder _pushes = pushes ?? throw new ArgumentNullException(nameof(pushes));

    public CilMethodBody Keep(AddressedBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var movable = _structs.Find(body);
        if (movable.IsEmpty) return body.Body;
        var instructions = body.Body.Instructions;
        var entries = _entries.Find(body.Body);
        var kept = new List<(int Before, ImmutableArray<Computed> Arguments)>();
        // The last instruction so far that a struct cannot wait for in a call's lanes: one that another than the one before goes to,
        // or that calls or may throw.
        var interruption = -1;
        for (var call = 0; call < instructions.Length; call++)
        {
            if (entries.Contains(instructions[call].Offset)) interruption = call;
            if (instructions[call] is not { Operation: CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var callee } } ||
                !body.Validated.InstructionEntryStacks.TryGetValue(instructions[call].Offset, out var stack))
            {
                if (!LaneKeepingOperations.Contains(instructions[call].Operation)) interruption = call;
                continue;
            }
            var arguments = callee.CallStackEffect(instructions[call].Operation).Pops;
            var (start, pushed) = _pushes.Find(instructions, entries, call, arguments);
            var computed = OverAStruct(body, movable, callee, call, stack.Length - pushed - 1, stack.Length - arguments, interruption);
            if (!computed.IsEmpty) kept.Add((start, computed));
            interruption = call;
        }
        return kept.Count == 0 ? body.Body : WithLocals(body.Body, kept);
    }

    // An argument that goes to a local of its type, or whose push can move.
    private readonly record struct Computed(CliTypeIdentity Type, int? Push);

    // The arguments from the slot down to the struct that waits under them for more than pushes, or none.
    private static ImmutableArray<Computed> OverAStruct(AddressedBody body, ImmutableHashSet<int> movable, MethodInstanceModel callee,
        int call, int top, int first, int interruption)
    {
        var parameters = callee.Signature.ParameterSignatureTypes;
        // The receiver, which has no parameter of its own, is under them all.
        var parameterless = body.Validated.InstructionEntryStacks[body.Body.Instructions[call].Offset].Length - parameters.Length;
        var arguments = ImmutableArray.CreateBuilder<Computed>();
        for (var slot = top; slot >= first && slot >= parameterless; slot--)
        {
            var producer = body.Origins.SoleProducer(call, slot);
            if (producer is { } load && movable.Contains(load)) return load < interruption ? arguments.ToImmutable() : [];
            var type = parameters[slot - parameterless];
            if (type.StackKind == CliValueKind.ValueType) return [];
            arguments.Add(new(type, producer is { } push && IsTheSameAnywhere(body.Body.Instructions[push].Operation) ? push : null));
        }
        return [];
    }

    private static bool IsTheSameAnywhere(CilOperation operation) => operation is
        CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress or
        CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull;

    private static CilMethodBody WithLocals(CilMethodBody body, List<(int Before, ImmutableArray<Computed> Arguments)> kept)
    {
        var replacements = body.Instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var argument in kept.SelectMany(static call => call.Arguments))
        {
            if (argument.Push is { } push) replacements[push].Clear();
        }
        var types = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        foreach (var (before, arguments) in kept)
        {
            var stores = new List<CilInstruction>();
            var pushes = new Stack<CilInstruction>();
            foreach (var argument in arguments)
            {
                if (argument.Push is { } push)
                {
                    pushes.Push(RenumberedInstructions.Copy(body.Instructions[push], body.Instructions[push].Operand));
                    continue;
                }
                var local = body.Locals.Length + types.Count;
                types.Add(argument.Type);
                stores.Add(Local(CilOperation.StoreLocal, local));
                pushes.Push(Local(CilOperation.LoadLocal, local));
            }
            replacements[before].InsertRange(0, [.. stores, .. pushes]);
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = body.Locals.AddRange(types.Select(static type => type.StackKind)),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(types),
        };
    }

    private static CilInstruction Local(CilOperation operation, int local) => new(0, 0, operation, new CilOperand.Index(local));
}
