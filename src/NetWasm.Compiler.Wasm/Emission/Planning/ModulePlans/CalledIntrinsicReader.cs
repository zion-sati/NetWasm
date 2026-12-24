// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// One pass over the program's instructions.
internal sealed class CalledIntrinsicReader(IRuntimeIntrinsicRegistry intrinsics) : ICalledIntrinsicReader
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public ImmutableHashSet<RuntimeIntrinsic> Read(ImmutableArray<StructuredMethodEmission> methodEmissions)
    {
        var called = ImmutableHashSet.CreateBuilder<RuntimeIntrinsic>();
        foreach (var emission in methodEmissions)
        {
            foreach (var instruction in emission.Method.Header.Instructions)
            {
                if (instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
                    _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic))
                {
                    called.Add(intrinsic);
                }
            }
        }
        return called.ToImmutable();
    }
}
