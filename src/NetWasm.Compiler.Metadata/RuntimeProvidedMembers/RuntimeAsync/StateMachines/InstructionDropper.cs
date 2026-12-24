// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal sealed class InstructionDropper : IInstructionDropper
{
    public void Drop(MoveNextRewrite rewrite, int start, int count)
    {
        ArgumentNullException.ThrowIfNull(rewrite);
        Array.Fill(rewrite.Removed, true, start, count);
        Array.Fill(rewrite.Blocked, true, start, count);
    }
}
