// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using Microsoft.Win32.SafeHandles;

namespace System.Runtime.InteropServices.FileSystem;

internal sealed class SafeFileHandleAdopter : IOpenedFileAdopter
{
    public void Adopt(FileOpening opened) => opened.Handle = SafeFileHandle.FromOpened(opened);
}
