// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class ArrayStackValueReader(IStackEffectResolver stackEffects, ISlotAccessReader accesses) : IArrayStackValueReader
{
    private readonly IStackEffectResolver _stackEffects = stackEffects ??
        throw new ArgumentNullException(nameof(stackEffects));
    private readonly ISlotAccessReader _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));

    public IReadOnlyList<ArrayStackValue> Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlySet<Slot> exposed)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(exposed);
        var values = new List<ArrayStackValue>();
        foreach (var instruction in block.Instructions.AsSpan(0, block.Instructions.Length - 1))
        {
            // Only reached blocks are followed, and the validator records the stack each of their instructions starts with.
            var depth = controlFlow.InstructionEntryStacks[instruction.Offset].Length;
            if (values.Count != depth)
            {
                values.Clear();
                values.AddRange(Enumerable.Repeat(ArrayStackValue.Unknown, depth));
            }
            switch (instruction.Operation)
            {
                case CilOperation.LoadLocal or CilOperation.LoadArgument:
                    var loaded = _accesses.Read(instruction)!.Value.Slot;
                    values.Add(exposed.Contains(loaded) ? ArrayStackValue.Unknown : new ArrayStackValue(ArrayStackValueKind.Slot, loaded));
                    continue;
                case CilOperation.StoreLocal or CilOperation.StoreArgument:
                    var slot = _accesses.Read(instruction)!.Value.Slot;
                    values.RemoveAt(values.Count - 1);
                    // A value read from the slot before the store is its old one.
                    for (var index = 0; index < values.Count; index++)
                    {
                        if (values[index].Kind != ArrayStackValueKind.Unknown && values[index].Slot == slot)
                        {
                            values[index] = ArrayStackValue.Unknown;
                        }
                    }
                    continue;
                case CilOperation.Duplicate:
                    values.Add(values[^1]);
                    continue;
                case CilOperation.LoadArrayLength when values[^1].Kind == ArrayStackValueKind.Slot:
                    values[^1] = values[^1] with { Kind = ArrayStackValueKind.Length };
                    continue;
                case CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
                    CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt
                    when values[^1].Kind == ArrayStackValueKind.Length:
                    continue;
            }
            if (_stackEffects.Resolve(instruction) is not var (pops, pushes))
            {
                // An instruction this does not follow ends what the stack can say; the next one's depth resets it.
                values.Clear();
                continue;
            }
            values.RemoveRange(values.Count - pops, pops);
            values.AddRange(Enumerable.Repeat(ArrayStackValue.Unknown, pushes));
        }
        return values;
    }
}
