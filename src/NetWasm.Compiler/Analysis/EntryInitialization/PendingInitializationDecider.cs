// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal sealed class PendingInitializationDecider(ITypeInitializationReader initializations) : IPendingInitializationDecider
{
    private readonly ITypeInitializationReader _initializations = initializations ??
        throw new ArgumentNullException(nameof(initializations));

    public bool IsPending(StaticFieldOwner owner, EntryInitializationState state)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(state);
        if (!state.Initializations.TryGetValue(owner.Type, out var initialization))
        {
            state.Initializations[owner.Type] = initialization = _initializations.Read(owner.Type);
        }
        return initialization != TypeInitialization.None && !state.Checked.Contains(owner.InitializationKey);
    }
}
