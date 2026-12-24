// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// Classifies each await of a runtime-async method's CIL as the lowering takes it.
internal interface IRuntimeAsyncAwaitClassifier
{
    ImmutableArray<RuntimeAsyncAwait> Classify(CilMethodBody body, EntityKey helpers);
}
