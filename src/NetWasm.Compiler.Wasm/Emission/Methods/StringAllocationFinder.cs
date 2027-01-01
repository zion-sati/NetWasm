// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class StringAllocationFinder(IRuntimeIntrinsicRegistry intrinsics) : IStringAllocationFinder
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public ImmutableHashSet<int> Find(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return [.. method.Blocks.Values.SelectMany(static block => block.Instructions).Where(IsAllocation).Select(static call => call.Offset)];
    }

    private bool IsAllocation(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call &&
        instruction.Operand switch
        {
            CilOperand.MethodInstance instance => instance.Value.Definition.Key,
            CilOperand.Entity entity => entity.Key,
            _ => (EntityKey?)null,
        } is { } called &&
        _intrinsics.TryGetIntrinsic(called, out var intrinsic) && intrinsic == RuntimeIntrinsic.StringAllocate;
}
