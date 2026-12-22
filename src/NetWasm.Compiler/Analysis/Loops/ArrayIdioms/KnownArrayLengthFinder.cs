// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal sealed class KnownArrayLengthFinder : IKnownArrayLengthFinder
{
    public IReadOnlyDictionary<int, int> Find(CilMethodBody body)
    {
        var instructions = body.Instructions;
        var stores = new Dictionary<int, int>();
        var addressed = new HashSet<int>();
        var transfer = instructions.Length;
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            switch (instruction)
            {
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }:
                    stores[local] = stores.ContainsKey(local) ? -1 : index;
                    break;
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } }:
                    addressed.Add(local);
                    break;
            }
            if (transfer == instructions.Length &&
                (instruction.Operand is CilOperand.BranchTarget ||
                 instruction.Operation is CilOperation.Throw or CilOperation.Rethrow or CilOperation.EndFinally or
                     CilOperation.EndFilter or CilOperation.Return))
            {
                transfer = index;
            }
        }
        var protectedFrom = body.ExceptionRegions.Select(region => region.TryOffset).DefaultIfEmpty(int.MaxValue).Min();
        var lengths = new Dictionary<int, int>();
        foreach (var (local, store) in stores)
        {
            if (store >= 2 && store < transfer && instructions[store].Offset < protectedFrom && !addressed.Contains(local) &&
                instructions[store - 1].Operation == CilOperation.NewArray &&
                instructions[store - 2] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= 0 and var length } })
            {
                lengths[local] = length;
            }
        }
        return lengths;
    }
}
