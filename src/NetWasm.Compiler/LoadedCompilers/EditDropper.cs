// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Forgets an edit that the page does not get. The files on the disk are still those of the compile before, which is read again.</summary>
internal sealed class EditDropper(WorkAfterAnswer work, HeldCompileSlot slot) : IEditDropper
{
    private readonly WorkAfterAnswer _work = work ?? throw new ArgumentNullException(nameof(work));
    private readonly HeldCompileSlot _slot = slot ?? throw new ArgumentNullException(nameof(slot));

    public void Drop()
    {
        _work.Steps.Clear();
        _slot.Read = null;
    }
}
