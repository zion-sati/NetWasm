// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// The copy says what an argument is on entry, so one the body stores, or takes the address of, is left out.
internal sealed class CopyArgumentTypeReader : ICopyArgumentTypeReader
{
    public IReadOnlyDictionary<int, CliTypeIdentity> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var types = new Dictionary<int, CliTypeIdentity>();
        foreach (var (argument, value) in body.MethodInstance?.KnownArguments?.Arguments ?? [])
        {
            if ((value is KnownObjectOrNull maybe ? maybe.Type : value.ExactType) is { } type) types.Add(argument, type);
        }
        if (types.Count == 0) return types;
        foreach (var instruction in body.Instructions)
        {
            if (instruction is
                {
                    Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress,
                    Operand: CilOperand.Index { Value: var argument },
                })
            {
                types.Remove(argument);
            }
        }
        return types;
    }
}
