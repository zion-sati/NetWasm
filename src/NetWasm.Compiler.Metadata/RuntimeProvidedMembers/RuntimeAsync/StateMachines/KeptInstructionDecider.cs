// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal sealed class KeptInstructionDecider : IKeptInstructionDecider
{
    public bool Keeps(MoveNextRewrite rewrite, int position)
    {
        ArgumentNullException.ThrowIfNull(rewrite);
        return position < rewrite.Removed.Length && !rewrite.Removed[position];
    }
}
