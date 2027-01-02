// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

// Walks each block with what its locals hold, keeping the locals of each class, so a load only sees those of its own. The
// classes are made at the block's first load that needs them: most blocks have none, and a method has many locals.
internal sealed class LocalLoadReader(ILocalValueFlow flow, IHeldValueRunner runner) : ILocalLoadReader
{
    private readonly ILocalValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IHeldValueRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));

    public LocalLoads Read(LocalMethod method, IReadOnlySet<int> locals)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(locals);
        var loads = locals.ToDictionary(static local => local, static _ => new List<LocalLoad>());
        var stores = new Dictionary<(int Block, int Local), int>();
        var blocks = _flow.Find(method);
        for (var number = 0; number < blocks.Length; number++)
        {
            var (code, held) = (blocks[number].Code, blocks[number].Held.ToArray());
            Dictionary<int, HashSet<int>>? classes = null;
            for (var index = 0; index < code.Length; index++)
            {
                if (code[index].Operand is not CilOperand.Index { Value: var local }) continue;
                if (code[index].Operation == CilOperation.LoadLocal && loads.TryGetValue(local, out var read))
                {
                    var value = held[local];
                    read.Add(new(code[index].Offset, number, value, value.Class == HeldValue.Constant
                        ? []
                        : [.. (classes ??= Classes(locals, held))[value.Class].Where(other => other != local)
                            .Select(other => new DerivedLoad(other, unchecked(value.Offset - held[other].Offset)))]));
                }
                else if (code[index].Operation == CilOperation.StoreLocal)
                {
                    var stored = _runner.Run(method, code, index, held);
                    if (classes is not null && locals.Contains(local))
                    {
                        classes[held[local].Class].Remove(local);
                        if (!classes.TryGetValue(stored.Class, out var named)) classes.Add(stored.Class, named = []);
                        named.Add(local);
                    }
                    held[local] = stored;
                    stores[(number, local)] = stores.GetValueOrDefault((number, local)) + 1;
                }
            }
        }
        return new(loads, stores);
    }

    private static Dictionary<int, HashSet<int>> Classes(IReadOnlySet<int> locals, HeldValue[] held) =>
        locals.GroupBy(local => held[local].Class).ToDictionary(static group => group.Key, static group => group.ToHashSet());
}
