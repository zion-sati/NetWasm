// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Edits;

namespace NetWasm.FastEdits.Sessions;

/// <summary>Leaves what this process holds once the project is open, or could not be opened. The system may end it before its first edit.</summary>
internal sealed class MemoryNotingOpener(ISessionOpener opener, ILastMemoryWriter last, string notePath) : ISessionOpener
{
    private readonly ISessionOpener _opener = opener ?? throw new ArgumentNullException(nameof(opener));
    private readonly ILastMemoryWriter _last = last ?? throw new ArgumentNullException(nameof(last));
    private readonly string _notePath = notePath ?? throw new ArgumentNullException(nameof(notePath));

    public SessionState Open(SessionNote note, CancellationToken cancellationToken)
    {
        try
        {
            return _opener.Open(note, cancellationToken);
        }
        finally
        {
            _last.Write(_notePath);
        }
    }
}
