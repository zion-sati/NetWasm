// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal sealed class OwnTypeTriggerDecider(ITypeInitializationReader initializations) : IOwnTypeTriggerDecider
{
    private readonly ITypeInitializationReader _initializations = initializations ??
        throw new ArgumentNullException(nameof(initializations));

    public bool Triggers(CilMethodBody body, StaticFieldOwner owner)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(owner);
        return OwnTypeInitialization.TriggeredByInvocation(body.Method) &&
            new StaticFieldOwner(body.Method.DeclaringType, body.MethodInstance?.DeclaringType).Initializes(owner) &&
            _initializations.Read(owner.Type) == TypeInitialization.Precise;
    }
}
