// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Follows a stored value back past what leaves it as it is, or an integer 0 as a 0: a nop, a prefix, a widening, and
// the copies of one value several places keep. C# compiles `a = b = 0` to the constant, a dup, the store of the static b
// and then of a; an instance field's object is under the value, so its value goes through a local: dup, stloc, the store
// of b, ldloc, the store of a. Reusing a field's loads leaves the same dup and stloc before the store of a field read
// later.
internal sealed class StoredValueFinder : IStoredValueFinder
{
    public int? Find(ImmutableArray<CilInstruction> instructions, int store)
    {
        // The local whose value is followed, until the store of its copy.
        int? local = null;
        var index = store - 1;
        while (index >= 0)
        {
            switch (instructions[index])
            {
                case
                {
                    Operation: CilOperation.Nop or CilOperation.Volatile or CilOperation.Unaligned or CilOperation.Duplicate or
                    CilOperation.ConvertInt64 or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt,
                }:
                    break;
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var copied } }
                    when FollowsCopy(instructions, index):
                    if (copied == local) local = null;
                    break;
                case { Operation: CilOperation.StoreStaticField } when FollowsCopy(instructions, index):
                    break;
                case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } }
                    when local is null && index > 0 && instructions[index - 1].Operation == CilOperation.StoreField:
                    // The store before the load took the value the local was given.
                    local = loaded;
                    index--;
                    break;
                default:
                    return local is null ? index : null;
            }

            index--;
        }

        return null;
    }

    private static bool FollowsCopy(ImmutableArray<CilInstruction> instructions, int index) =>
        index > 0 && instructions[index - 1].Operation == CilOperation.Duplicate;
}
