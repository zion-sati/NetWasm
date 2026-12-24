// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// Drops MoveNext instructions that go with their block, so nothing kept may branch to them.
internal interface IInstructionDropper
{
    void Drop(MoveNextRewrite rewrite, int start, int count);
}
