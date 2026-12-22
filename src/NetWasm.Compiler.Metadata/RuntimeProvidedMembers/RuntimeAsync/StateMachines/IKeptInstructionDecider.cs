// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// Whether MoveNext has an instruction at the position that the rewrite does not remove.
internal interface IKeptInstructionDecider
{
    bool Keeps(MoveNextRewrite rewrite, int position);
}
