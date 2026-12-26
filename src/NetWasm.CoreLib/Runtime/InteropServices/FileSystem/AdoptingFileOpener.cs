// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Threading;
using System.Threading.Tasks;

namespace System.Runtime.InteropServices.FileSystem;

// Ends an open with the file's handle, or with the exception of what the host reported.
internal sealed class AdoptingFileOpener(IWaitingFileOpener opener, IOpenedFileAdopter files) : IWaitingFileOpener
{
    private readonly IWaitingFileOpener _opener = opener ?? throw new ArgumentNullException(nameof(opener));
    private readonly IOpenedFileAdopter _files = files ?? throw new ArgumentNullException(nameof(files));

    public async Task OpenAsync(FileOpening opening, CancellationToken cancellationToken)
    {
        await _opener.OpenAsync(opening, cancellationToken).ConfigureAwait(false);
        _files.Adopt(opening);
    }
}
