// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// Every offset a branch can reach, and every protected region's boundaries: control can arrive there
// other than by falling through.
internal sealed class ArrivalOffsetFinder : IArrivalOffsetFinder
{
    public HashSet<int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var targets = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget branch) targets.Add(branch.Offset);
        }
        foreach (var region in body.ExceptionRegions)
        {
            targets.Add(region.TryOffset);
            targets.Add(region.HandlerOffset);
            targets.Add(region.TryOffset + region.TryLength);
            targets.Add(region.HandlerOffset + region.HandlerLength);
            if (region.FilterOffset is { } filter) targets.Add(filter);
        }
        return targets;
    }
}
