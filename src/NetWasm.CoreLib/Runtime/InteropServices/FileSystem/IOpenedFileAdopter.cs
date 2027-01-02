// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.FileSystem;

// Gives an opened file its handle, which closes it when nobody else does. Throws if the file could not be opened.
internal interface IOpenedFileAdopter
{
    void Adopt(FileOpening opened);
}
