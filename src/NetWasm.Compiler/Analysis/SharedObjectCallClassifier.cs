// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// An unbounded virtual call on object with as many targets as the preset shares at uses the shared body for it; the
// shared body's own call dispatches.
internal sealed class SharedObjectCallClassifier(IObjectDispatchSharing sharing) : ISharedObjectCallClassifier
{
    private readonly IObjectDispatchSharing _sharing = sharing ?? throw new ArgumentNullException(nameof(sharing));

    public bool Shares(DispatchDeclaration call, ImmutableArray<DispatchTargetModel> targets, MethodInstanceModel? body)
    {
        ArgumentNullException.ThrowIfNull(call);
        return body is not null && call.Caller != body.CanonicalName && call.Operation == CilOperation.CallVirtual &&
            call.ReceiverBound is null && !targets.IsDefault && _sharing.Shares(targets.Length);
    }
}
