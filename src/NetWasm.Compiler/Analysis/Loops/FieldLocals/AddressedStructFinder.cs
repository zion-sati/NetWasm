// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// A struct local is there from the start of the method, so every loop finds it.
internal sealed class AddressedStructFinder : ILoopFieldOwnerFinder
{
    public ImmutableArray<LoopFieldOwner> Find(CilMethodBody body, MethodBranchLayout layout, IReadOnlyList<RoslynLoop> loops)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(loops);
        ImmutableArray<RoslynLoop> all = [.. loops];
        return
        [
            .. loops
                .SelectMany(static loop => Enumerable.Range(loop.Jump + 1, loop.End - loop.Jump))
                .Where(index => body.Instructions[index].Operation == CilOperation.LoadLocalAddress)
                .Select(index => ((CilOperand.Index)body.Instructions[index].Operand).Value)
                .Where(local => body.LocalSignatureTypes[local].StackKind == CliValueKind.ValueType)
                .Distinct()
                .Select(local => new LoopFieldOwner(local, body.LocalSignatureTypes[local], all)),
        ];
    }
}
