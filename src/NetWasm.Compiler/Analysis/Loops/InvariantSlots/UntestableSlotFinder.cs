// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal sealed class UntestableSlotFinder(IAddressTakenVariableFinder addressTaken) : IUntestableSlotFinder
{
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public HashSet<Slot> Find(CilMethodBody body)
    {
        var excluded = _addressTaken.Find(body.Instructions);
        // An argument a known-argument copy fixes to null throws at every access, which no test can spare.
        if (body.MethodInstance?.KnownArguments is { } known)
        {
            excluded.UnionWith(known.Arguments.Where(static argument => argument.Value is KnownNull)
                .Select(static argument => new Slot(true, argument.Index)));
        }
        return excluded;
    }
}
