// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FlagVersioning;

// The int locals whose every store is of 0 or 1, right after it is loaded.
internal sealed class FlagLocalFinder(INonFallthroughEntryFinder entries, ILocalUseReader uses) : IFlagLocalFinder
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));

    public IReadOnlyList<(int Local, LocalUses Uses)> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var entered = _entries.Find(body);
        return
        [
            .. _uses.Read(body)
                .Where(pair => body.Locals[pair.Key] == CliValueKind.I4 && pair.Value.Addresses.IsEmpty && pair.Value.Stores.All(StoresFlag))
                .OrderBy(static pair => pair.Key)
                .Select(static pair => (pair.Key, pair.Value)),
        ];

        bool StoresFlag(int store) =>
            !entered.Contains(instructions[store].Offset) &&
            instructions[store - 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 0 or 1 } };
    }
}
