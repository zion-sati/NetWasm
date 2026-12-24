// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal sealed class FreshFieldDefaultReader : IFreshFieldDefaultReader
{
    public FreshValue? Read(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.StackKind switch
        {
            CliValueKind.I4 => new FreshValue.Constant(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            CliValueKind.I8 => new FreshValue.Constant(CilOperation.LoadInt64, new CilOperand.ConstantI8(0)),
            CliValueKind.ManagedReference => new FreshValue.Constant(CilOperation.LoadNull, new CilOperand.None()),
            _ => null,
        };
    }
}
