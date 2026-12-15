// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm adaptation: WASI has no device files, FIFOs or hard links (NetWasm's link() fails with ENOTSUP), and a
// library cannot reach CoreLib's Interop.Sys. Devices and FIFOs throw what upstream's Windows build throws; a hard
// link kept as a link throws PlatformNotSupportedException naming TarHardLinkMode.CopyContents, which works.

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

        // NetWasm: File.CreateHardLink fails with an IOException that only says "not supported", so say what works.
        private void ExtractAsHardLink(string targetFilePath, string hardLinkFilePath)
        {
            Debug.Assert(EntryType is TarEntryType.HardLink);
            Debug.Assert(!string.IsNullOrEmpty(targetFilePath));
            Debug.Assert(!string.IsNullOrEmpty(hardLinkFilePath));
            throw new PlatformNotSupportedException(SR.NetWasm_HardLinks_NotSupported);
        }
#pragma warning restore IDE0060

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
