// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm adaptation: WASI has no device files or FIFOs, and a library cannot reach CoreLib's Interop.Sys. Devices and
// FIFOs throw what upstream's Windows build throws. Hard links are upstream's File.CreateHardLink, which on NetWasm
// fails with an IOException (its link() returns ENOTSUP).

using System.Diagnostics;
using System.IO;

namespace System.Formats.Tar
{
    // Unix specific methods for the TarEntry class.
    public abstract partial class TarEntry
    {
#pragma warning disable IDE0060
        // NetWasm: as upstream's Windows build. Block devices are not supported on this platform.
        private void ExtractAsBlockDevice(string destinationFileName)
        {
            Debug.Assert(EntryType is TarEntryType.BlockDevice);
            throw new InvalidOperationException(SR.IO_DeviceFiles_NotSupported);
        }

        // NetWasm: as upstream's Windows build. Character devices are not supported on this platform.
        private void ExtractAsCharacterDevice(string destinationFileName)
        {
            Debug.Assert(EntryType is TarEntryType.CharacterDevice);
            throw new InvalidOperationException(SR.IO_DeviceFiles_NotSupported);
        }

        // NetWasm: as upstream's Windows build. Fifo files are not supported on this platform.
        private void ExtractAsFifo(string destinationFileName)
        {
            Debug.Assert(EntryType is TarEntryType.Fifo);
            throw new InvalidOperationException(SR.IO_FifoFiles_NotSupported);
        }
#pragma warning restore IDE0060

        // Unix specific implementation of the method that extracts the current entry as a hard link.
        private void ExtractAsHardLink(string targetFilePath, string hardLinkFilePath)
        {
            Debug.Assert(EntryType is TarEntryType.HardLink);
            Debug.Assert(!string.IsNullOrEmpty(targetFilePath));
            Debug.Assert(!string.IsNullOrEmpty(hardLinkFilePath));
            File.CreateHardLink(hardLinkFilePath, targetFilePath);
        }

        // On Unix-like systems no explicit step is needed to make a file sparse: the kernel
        // creates a hole whenever a write is preceded by a seek past the previous end. Most
        // modern file systems (ext4, btrfs, xfs, APFS, ...) support sparse files; on those that
        // do not, the SetLength call performed after the segment copy will still produce a
        // correct (but fully allocated) result.
#pragma warning disable IDE0060
        private static void TryMarkFileSparse(FileStream fs)
        {
        }
#pragma warning restore IDE0060
    }
}
