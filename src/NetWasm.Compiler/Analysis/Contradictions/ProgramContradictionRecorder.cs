// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;

namespace NetWasm.Compiler.Analysis.Contradictions;

// The checks run side by side, so of several contradictions the first by its text is kept, which is the same one in every
// compile.
internal sealed class ProgramContradictionRecorder(PendingContradiction pending) : IProgramContradictionRecorder
{
    private readonly PendingContradiction _pending = pending ?? throw new ArgumentNullException(nameof(pending));
    private readonly Lock _gate = new();

    public void Record(string contradiction)
    {
        ArgumentException.ThrowIfNullOrEmpty(contradiction);
        lock (_gate)
        {
            if (_pending.Text is null || string.CompareOrdinal(contradiction, _pending.Text) < 0) _pending.Text = contradiction;
        }
    }
}
