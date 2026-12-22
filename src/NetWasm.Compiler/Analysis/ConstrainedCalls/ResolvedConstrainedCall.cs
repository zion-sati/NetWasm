// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

// A constrained call site with the method instance its implementation is on.
internal sealed record ResolvedConstrainedCall(ConstrainedCallSite Site, MethodInstanceModel Target)
{
    public CilOperation DirectOperation => Site.Call.Operation switch
    {
        // Resolving a sealed reference target does not prove its receiver
        // non-null. Keep callvirt so emission checks the loaded reference,
        // even when the target body never dereferences this.
        CilOperation.CallVirtual when !Site.ConcreteType.IsValueType => CilOperation.CallVirtual,
        CilOperation.Call or CilOperation.CallVirtual => CilOperation.Call,
        _ => CilOperation.LoadFunction,
    };
}
