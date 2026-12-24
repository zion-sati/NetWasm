// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// C# assigns an out or ref parameter and then tests it as `p = value; if (p is null)`, which reads back through the
// parameter what it has just stored there: the address (ldarg), the value, stobj, then ldarg and ldobj again. With
// nothing between the store and the load, nothing can have written the location in between, so a constant the location
// keeps whole is the constant loaded: the load becomes the constant, the store stays, and the folds after it decide the
// test. An attribute query answered as null (System.Text.Json's polymorphism options, read from a type that carries no
// [JsonPolymorphic]) then cuts the branch that would build the options. Only a parameter whose own value never changes
// in the method (no starg, no ldarga) qualifies, so both ldargs push the same address.
internal sealed class StoredParameterLoadForwarder(IStackEffectResolver stackEffects, INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private readonly IStackEffectResolver _stackEffects = stackEffects ?? throw new ArgumentNullException(nameof(stackEffects));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    // The int32 constants each location an int32 is stored into keeps whole, by the location's type.
    private static readonly FrozenDictionary<string, (int Minimum, int Maximum)> Int32Locations =
        new Dictionary<string, (int Minimum, int Maximum)>(StringComparer.Ordinal)
        {
            ["primitive:i4"] = (int.MinValue, int.MaxValue),
            ["primitive:u4"] = (int.MinValue, int.MaxValue),
            ["primitive:i1"] = (sbyte.MinValue, sbyte.MaxValue),
            ["primitive:u1"] = (byte.MinValue, byte.MaxValue),
            ["primitive:bool"] = (byte.MinValue, byte.MaxValue),
            ["primitive:i2"] = (short.MinValue, short.MaxValue),
            ["primitive:u2"] = (ushort.MinValue, ushort.MaxValue),
            ["primitive:char"] = (ushort.MinValue, ushort.MaxValue),
        }.ToFrozenDictionary(StringComparer.Ordinal);

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        IReadOnlySet<int>? entries = null;
        CilInstruction[]? rewritten = null;
        for (var index = 0; index + 2 < instructions.Length; index++)
        {
            if (instructions[index] is not { Operation: CilOperation.StoreObject, Operand: CilOperand.TypeIdentity { Value: var type } } ||
                instructions[index + 1] is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } ||
                instructions[index + 2] is not { Operation: CilOperation.LoadObject, Operand: CilOperand.TypeIdentity { Value: var loaded } } ||
                !loaded.Equals(type) && (Size(loaded) is not { } size || Size(type) != size))
            {
                continue;
            }
            entries ??= _entries.Find(body);
            if (entries.Contains(instructions[index + 1].Offset) || entries.Contains(instructions[index + 2].Offset) ||
                Producer(body, entries, index, depth: 1) is not { } value ||
                !ReadsBack(instructions[value], loaded) ||
                Producer(body, entries, index, depth: 2) is not { } address ||
                instructions[address] is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var stored } } ||
                stored != argument || Changes(instructions, argument))
            {
                continue;
            }
            rewritten ??= [.. instructions];
            rewritten[index + 1] = instructions[value] with
            {
                Offset = instructions[index + 1].Offset,
                NextOffset = instructions[index + 1].NextOffset,
            };
            rewritten[index + 2] = instructions[index + 2] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        }
        return rewritten is null ? body : body with { Instructions = [.. rewritten] };
    }

    // Whether the reload reads the stored constant itself: null stored as a reference, or an int32 constant within the
    // loaded type's range (stobj keeps the constant's low bytes, which the load extends as its type does). A native int
    // reloads as another stack kind, and an enum at a width this rule does not know, so both keep the reload.
    private static bool ReadsBack(CilInstruction value, CliTypeIdentity type) => value switch
    {
        { Operation: CilOperation.LoadNull } => !type.IsValueType,
        { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } } =>
            Int32Locations.TryGetValue(type.CanonicalName, out var range) && constant >= range.Minimum && constant <= range.Maximum,
        _ => false,
    };

    // The bytes a store or load of an integer moves. CIL has no stind.u1 or stind.u2, so a byte's, bool's or char's store
    // names i1 or i2 while its load names u1, bool or char: the same location, as long as the sizes match.
    private static int? Size(CliTypeIdentity type) => type.CanonicalName switch
    {
        "primitive:i1" or "primitive:u1" or "primitive:bool" => 1,
        "primitive:i2" or "primitive:u2" or "primitive:char" => 2,
        "primitive:i4" or "primitive:u4" => 4,
        _ => null,
    };

    // The instruction that pushed the value at `depth` from the top of the consumer's entry stack (1 is the top), walking
    // back through its block and on past the one branch that alone enters it with nothing falling in (the branch around a
    // guard's throw, as an argument check leaves the address it checked under the stack). Null where another path could
    // reach the consumer with another value, or the walk meets an instruction whose stack effect it does not follow, or
    // one that pushes more than the one value.
    private int? Producer(CilMethodBody body, IReadOnlySet<int> entries, int consumer, int depth)
    {
        var instructions = body.Instructions;
        var need = depth;
        for (var index = consumer - 1; index >= 0; index--)
        {
            if (entries.Contains(instructions[index + 1].Offset))
            {
                if (ControlTransfers.FallsThrough(instructions[index]) || SoleBranch(body, instructions[index + 1].Offset) is not { } branch ||
                    _stackEffects.Resolve(instructions[branch]) is not var (branchPops, branchPushes))
                {
                    return null;
                }
                need += branchPops - branchPushes;
                index = branch;
                continue;
            }
            if (EndsBlock(instructions[index]) || _stackEffects.Resolve(instructions[index]) is not var (pops, pushes))
            {
                return null;
            }
            if (need <= pushes)
            {
                return pushes == 1 ? index : null;
            }
            need += pops - pushes;
        }
        return null;
    }

    // The one instruction that branches to the offset, if no other branch, switch or protected region boundary enters it.
    private static int? SoleBranch(CilMethodBody body, int offset)
    {
        foreach (var region in body.ExceptionRegions)
        {
            if (offset == region.TryOffset || offset == region.TryOffset + region.TryLength || offset == region.HandlerOffset ||
                offset == region.HandlerOffset + region.HandlerLength || region.FilterOffset == offset)
            {
                return null;
            }
        }
        int? sole = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (body.Instructions[index].Operand is CilOperand.BranchTarget { Offset: var target } && target == offset)
            {
                if (sole is not null) return null;
                sole = index;
            }
        }
        return sole;
    }

    private static bool EndsBlock(CilInstruction instruction) =>
        instruction.Operand is CilOperand.BranchTarget ||
        instruction.Operation is CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or
            CilOperation.Leave or CilOperation.EndFinally or CilOperation.EndFilter;

    private static bool Changes(IReadOnlyList<CilInstruction> instructions, int argument)
    {
        foreach (var instruction in instructions)
        {
            if (instruction is { Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var changed } } &&
                changed == argument)
            {
                return true;
            }
        }
        return false;
    }
}
