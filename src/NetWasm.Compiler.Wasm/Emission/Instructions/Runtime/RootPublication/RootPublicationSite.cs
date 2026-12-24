// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

// One safepoint's publication: the method's context, the safepoint's offset and roots, and the root each physical slot holds.
internal sealed record RootPublicationSite(
    MethodEmissionContext Context,
    int Offset,
    SafepointRootMap Safepoint,
    bool ConstructorCall,
    ImmutableArray<RootSource> Roots,
    ImmutableArray<RootSource?> BySlot);
