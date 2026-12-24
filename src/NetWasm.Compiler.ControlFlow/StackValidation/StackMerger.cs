// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Stacks that meet must agree, except that a native int and a managed pointer may meet at one depth, as
// C# emits for `ref *(T*)null` against a real reference; desktop .NET's importer takes the pair as a managed
// pointer. Both are pointer-sized and share their slot's local, and a managed pointer outside the heap is no root.
internal sealed class StackMerger : IStackMerger
{
    public ImmutableArray<CliValueKind>? Merge(ImmutableArray<CliValueKind> existing, ImmutableArray<CliValueKind> incoming)
    {
        if (existing.Length != incoming.Length)
        {
            return null;
        }
        var merged = ImmutableArray.CreateBuilder<CliValueKind>(existing.Length);
        for (var index = 0; index < existing.Length; index++)
        {
            var (left, right) = (existing[index], incoming[index]);
            if (left == right)
            {
                merged.Add(left);
            }
            else if (left is CliValueKind.NativeInt or CliValueKind.ManagedAddress &&
                     right is CliValueKind.NativeInt or CliValueKind.ManagedAddress)
            {
                merged.Add(CliValueKind.ManagedAddress);
            }
            else
            {
                return null;
            }
        }
        return merged.MoveToImmutable();
    }
}
