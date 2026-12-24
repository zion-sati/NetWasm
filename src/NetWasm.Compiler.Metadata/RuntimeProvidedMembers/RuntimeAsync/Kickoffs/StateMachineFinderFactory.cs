// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

internal static class StateMachineFinderFactory
{
    public static IStateMachineKickoffFinder CreateKickoffs() => new StateMachineKickoffFinder("AsyncStateMachineAttribute");

    public static IAsyncIteratorMemberFinder CreateIteratorMembers() =>
        new AsyncIteratorMemberFinder(new StateMachineKickoffFinder("AsyncIteratorStateMachineAttribute"));
}
