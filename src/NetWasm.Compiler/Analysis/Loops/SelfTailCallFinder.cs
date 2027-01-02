// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal sealed class SelfTailCallFinder(ICalledMethodResolver calledMethods) : ISelfTailCallFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public ImmutableArray<int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance is not { } method || !body.Method.IsStatic) return [];
        var instructions = body.Instructions;
        var sites = ImmutableArray.CreateBuilder<int>();
        for (var index = 0; index + 1 < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (instruction.Operation == CilOperation.Call && !instruction.Suspends &&
                instructions[index + 1].Operation == CilOperation.Return &&
                _calledMethods.Resolve(instruction) is { } called && called.CanonicalName == method.CanonicalName)
            {
                sites.Add(index);
            }
        }
        return sites.ToImmutable();
    }
}
