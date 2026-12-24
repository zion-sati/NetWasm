// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal sealed class DispatchIntrinsicEmitterFinder : IDispatchIntrinsicEmitterFinder
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics;
    private readonly Dictionary<RuntimeIntrinsic, IDispatchIntrinsicEmitter> _emitters;

    public DispatchIntrinsicEmitterFinder(IRuntimeIntrinsicRegistry intrinsics, IEnumerable<DispatchIntrinsicRegistration> registrations)
    {
        _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
        ArgumentNullException.ThrowIfNull(registrations);
        // A second emitter for an intrinsic is a composition error, which the dictionary rejects.
        _emitters = registrations.ToDictionary(static registration => registration.Intrinsic, static registration => registration.Emitter);
    }

    public IDispatchIntrinsicEmitter? Find(EntityKey method) =>
        _intrinsics.TryGetIntrinsic(method, out var intrinsic) ? _emitters.GetValueOrDefault(intrinsic) : null;
}
