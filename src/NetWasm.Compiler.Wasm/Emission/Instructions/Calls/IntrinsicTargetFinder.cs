// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

// The calls of one method have one array of targets between them (ReachableProgramBuilder.DispatchCallSites), often of
// thousands, so each array is read once. The answers live as long as the compile's intrinsics.
internal sealed class IntrinsicTargetFinder(IRuntimeIntrinsicRegistry intrinsics) : IIntrinsicTargetFinder
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly ConcurrentDictionary<ImmutableArray<DispatchTargetModel>, bool> _found = [];

    public bool Find(ImmutableArray<DispatchTargetModel> targets) =>
        _found.GetOrAdd(targets, static (targets, intrinsics) => targets.Any(target => intrinsics.TryGetIntrinsic(target.Method.Definition.Key, out _)), _intrinsics);
}
