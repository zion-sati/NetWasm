// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IKickoffAwaitBuilder
{
    // The kickoff as Roslyn wrote it, awaiting the task it returns without its caller's context, as the caller would
    // await the task itself.
    CilMethodBody Build(MethodInstanceModel kickoff, CilMethodBody kickoffBody);
}
