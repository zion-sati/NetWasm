// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

internal sealed class DelegateInvokeFinder(IInvokedDelegateReader invoked) : IDelegateInvokeFinder
{
    private readonly IInvokedDelegateReader _invoked = invoked ?? throw new ArgumentNullException(nameof(invoked));

    public ImmutableArray<MethodInstanceModel> Find(WasmEmissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return
        [
            .. _invoked.Read(request.Methods.Values
                    .Concat(request.ConstructedMethods.Values)
                    .SelectMany(static method => method.ProgramInstructions))
                .Concat(request.HostCallbacks.Select(static callback => callback.Invoke))
                .Concat(request.MemberExecution.DelegateInvocation?.Methods.Values ?? [])
                .DistinctBy(static method => method.DeclaringType.CanonicalName)
                .OrderBy(static method => method.DeclaringType.CanonicalName, StringComparer.Ordinal),
        ];
    }
}
