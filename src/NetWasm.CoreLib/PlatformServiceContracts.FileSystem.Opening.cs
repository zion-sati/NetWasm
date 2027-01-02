// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.WebAssembly
{
    using System.Runtime.InteropServices.FileSystem;

    public partial interface IFileSystem
    {
        // Opens files for File's async methods. A program's own file system answers at once.
        internal IWaitingFileOpener AsyncOpener => new SynchronousFileOpener();
    }
}

namespace System.Runtime.InteropServices.FileSystem
{
    using System.Runtime.InteropServices.WebAssembly;

    internal sealed partial class WasiFileSystem
    {
        IWaitingFileOpener IFileSystem.AsyncOpener => WasiFileSystemComposition.WaitingFileOpener;
    }
}
