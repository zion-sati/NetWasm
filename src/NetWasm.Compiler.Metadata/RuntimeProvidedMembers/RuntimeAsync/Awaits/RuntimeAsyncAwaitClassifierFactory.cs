// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// Composes the classifier the lowering and the suspension facts share.
internal static class RuntimeAsyncAwaitClassifierFactory
{
    public static IRuntimeAsyncAwaitClassifier Create() => new RuntimeAsyncAwaitClassifier(new ArrivalOffsetFinder(),
        new ConfiguringLocalFinder(), new ConfiguredCallFinder(), new DirectCallFinder(), new VirtualCallFinder(), new AwaitedTaskFinder());
}
