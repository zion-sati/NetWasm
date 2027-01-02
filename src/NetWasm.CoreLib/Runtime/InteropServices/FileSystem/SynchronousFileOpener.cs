// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace System.Runtime.InteropServices.FileSystem;

// Opens as the synchronous methods do, whose exceptions it throws from the call.
internal sealed class SynchronousFileOpener : IWaitingFileOpener
{
    public Task OpenAsync(FileOpening opening, CancellationToken cancellationToken)
    {
        var handle = SafeFileHandle.Open(
            opening.Path, opening.Mode, opening.Access, opening.Share, opening.Options, opening.PreallocationSize);
        opening.Handle = handle;
        if (opening.NeedsLength)
        {
            opening.Length = RandomAccess.GetLength(handle);
        }

        return Task.CompletedTask;
    }
}
