// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Runtime.InteropServices.FileSystem;

namespace Microsoft.Win32.SafeHandles
{
    public sealed partial class SafeFileHandle
    {
        // The handle of a file that was opened with a wait. Open and Init would ask the host again, so what they find out,
        // and what they throw, comes from the answers it gave.
        internal static SafeFileHandle FromOpened(FileOpening opened)
        {
            string fullPath = opened.Path;
            SafeFileHandle handle = Interop.Sys.Adopt(opened);
            if (handle.IsInvalid)
            {
                Interop.Error error = Interop.Sys.GetLastErrorInfo().Error;
                handle.Dispose();
                throw error switch
                {
                    // The opener has found the file's directory.
                    Interop.Error.ENOENT => new FileNotFoundException(System.SR.Format(System.SR.IO_FileNotFound_FileName, fullPath), fullPath),
                    Interop.Error.EISDIR => Interop.GetExceptionForIoErrno(Interop.Error.EACCES.Info(), fullPath),
                    _ => Interop.GetExceptionForIoErrno(error.Info(), fullPath),
                };
            }

            handle._path = fullPath;
            handle._canSeek = NullableBool.True;
            handle._cachedFileType = (int)FileHandleType.RegularFile;
            handle.IsAsync = false; // as Init
            return handle;
        }
    }
}
