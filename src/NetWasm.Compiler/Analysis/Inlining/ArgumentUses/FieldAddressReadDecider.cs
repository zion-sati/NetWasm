// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ArgumentUses;

internal sealed class FieldAddressReadDecider : IFieldAddressReadDecider
{
    // The field load consumes the address at once, so the slot neither changes nor stays reachable through it. A body
    // ends in ret, so an address load has a next instruction.
    public bool ReadsFieldOnly(CilMethodBody body, int address)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Instructions[address + 1].Operation == CilOperation.LoadField;
    }
}
