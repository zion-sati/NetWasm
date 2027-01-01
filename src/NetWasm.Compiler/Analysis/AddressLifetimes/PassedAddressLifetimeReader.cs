// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// The argument itself is followed through the callee first. Where that is lost, as in arithmetic on the address, the callee still
// may be one that no address given to it outlives.
internal sealed class PassedAddressLifetimeReader(ICalleeKeptAddressReader kept, ICallAddressLifetimeReader calls) : IPassedAddressLifetimeReader
{
    private readonly ICalleeKeptAddressReader _kept = kept ?? throw new ArgumentNullException(nameof(kept));
    private readonly ICallAddressLifetimeReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public bool Outlives(MethodInstanceModel callee, int argument)
    {
        ArgumentNullException.ThrowIfNull(callee);
        return _kept.Keeps(callee, argument) && _calls.Outlives(callee);
    }
}
