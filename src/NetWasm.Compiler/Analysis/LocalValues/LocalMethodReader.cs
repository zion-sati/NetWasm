// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

internal sealed class LocalMethodReader(IAddressTakenVariableFinder addresses) : ILocalMethodReader
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity UInt32 = CliTypeIdentity.Primitive("u4", CliValueKind.I4);

    private readonly IAddressTakenVariableFinder _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public LocalMethod Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var hidden = body.PinnedLocals.ToHashSet();
        hidden.UnionWith(_addresses.Find(body.Instructions).Where(static taken => !taken.Argument).Select(static taken => taken.Index));
        hidden.UnionWith(body.Instructions
            .Where(instruction => instruction.Operation == CilOperation.StoreLocal && body.ExceptionRegions.Any(region =>
                instruction.Offset >= region.HandlerOffset && instruction.Offset < region.HandlerOffset + region.HandlerLength))
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value));
        return new(body, hidden, Enumerable.Range(0, body.Locals.Length)
            .Where(local => !hidden.Contains(local) && (body.LocalSignatureTypes[local] == Int32 || body.LocalSignatureTypes[local] == UInt32))
            .ToHashSet());
    }
}
