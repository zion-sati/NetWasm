// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal sealed class FieldLoadCacheWriter : IFieldLoadCacheWriter
{
    public CilMethodBody Write(
        CilMethodBody body,
        IReadOnlyDictionary<int, FieldLoadRead> reads,
        IReadOnlyDictionary<int, FieldLoadKey> stores,
        IReadOnlySet<int> reused)
    {
        var instructions = body.Instructions;
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        var cached = new Dictionary<FieldLoadKey, int>();
        // The type of each key's first read.
        var types = new Dictionary<FieldLoadKey, CliTypeIdentity>();
        foreach (var read in reads.Values) types.TryAdd(read.Key, read.Type);
        foreach (var key in reused.Select(index => reads[index].Key).Distinct())
        {
            var type = types[key];
            locals.Add(type.StackKind);
            localTypes.Add(type);
            cached[key] = locals.Count - 1;
        }
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var (index, read) in reads)
        {
            var key = read.Key;
            if (!cached.TryGetValue(key, out var local)) continue;
            var load = new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(local));
            if (reused.Contains(index))
            {
                // The slot load goes with the field read; its offset keeps the local load.
                if (key.Owner is not null)
                {
                    replacements[index - 1] = [load];
                    replacements[index] = [];
                }
                else
                {
                    replacements[index] = [load];
                }
                continue;
            }
            replacements[index] = [instructions[index], new(0, 1, CilOperation.StoreLocal, new CilOperand.Index(local)), load];
        }
        var copied = false;
        foreach (var (index, key) in stores)
        {
            // The stored value stays on the stack for the store, and a copy goes to the local.
            if (!cached.TryGetValue(key, out var local)) continue;
            replacements[index] = [new(0, 1, CilOperation.Duplicate, new CilOperand.None()),
                new(0, 1, CilOperation.StoreLocal, new CilOperand.Index(local)), instructions[index]];
            copied = true;
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = locals.ToImmutable(),
            LocalSignatureTypes = localTypes.ToImmutable(),
            // The copy sits on the stack above everything the store takes.
            MaxStack = copied ? checked(body.MaxStack + 1) : body.MaxStack,
        };
    }
}
