// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IFallbackPublicationClassifier
{
    // The safepoints, by instruction offset, that may publish their roots on a rare branch alone (RarePublication), which
    // enters a lazy root frame itself; the path past it publishes nothing. It holds every one the emitter may defer
    // (more is safe: such a safepoint only counts as not entering the frame).
    ImmutableHashSet<int> Classify(StructuredMethod method, MethodEmissionContext context);
}

// A newobj that bumps its run inline publishes only on the bump's fallback (ObjectConstructionEmitter defers its roots)
// where ConditionalAllocationRoots holds. The emitter decides per instruction (not inside an active protected block,
// a filter, a static initializer guard or a finalizable type), so every newobj whose constructor call is no safepoint
// of its own is listed, in a method with exception groups too: one the emitter cannot defer after all publishes where
// it stands, which enters the frame as any lazy publication does. A constructor call that is a safepoint publishes on
// both paths, so its newobj enters the frame either way.
internal sealed class FallbackPublicationClassifier : IFallbackPublicationClassifier
{
    public ImmutableHashSet<int> Classify(StructuredMethod method, MethodEmissionContext context)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(context);
        return
        [
            .. method.Blocks.Values
                .SelectMany(static block => block.Instructions)
                .Where(instruction => context.RootMap.Safepoints.TryGetValue(instruction.Offset, out var point) &&
                    point.ConstructorCallRoots.IsEmpty && RarePublication.Is(instruction, point, context))
                .Select(static instruction => instruction.Offset),
        ];
    }
}
