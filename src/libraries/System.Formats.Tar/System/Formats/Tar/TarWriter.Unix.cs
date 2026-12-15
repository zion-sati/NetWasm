// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm adaptation: a library cannot reach CoreLib's Interop.Sys, so the entry is built from the public file API.
// The type comes from File.GetAttributes (which does not follow links): a symbolic link, a directory, or else a regular
// file. NetWasm cannot tell a FIFO, socket or device from a file through that API, so it is opened as a file, where
// upstream archives it as itself or fails. The mode is File.GetUnixFileMode's (on NetWasm rw-rw-rw- for files and
// rwxrwxrwx for directories) without group and other write, as Linux's default umask (022) leaves a new file, so the
// archive does not mark every entry world-writable; symbolic links take rwxrwxrwx, as Linux's lstat reports them. WASI has no owners, user or
// group names, link counts or device numbers: the entry has uid and gid 0, an empty user name and no group name, which is
// what upstream writes when getpwuid and getgrgid find no entry, and a file with a second hard link is archived with its
// contents, as TarHardLinkMode.CopyContents does.

using System.Diagnostics;
using System.IO;

namespace System.Formats.Tar
{
    // Unix specific methods for the TarWriter class.
    public sealed partial class TarWriter : IDisposable
    {
        // NetWasm: lstat's permission bits for a symbolic link on Linux.
        private const UnixFileMode SymbolicLinkMode =
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;

        // NetWasm: WASI has no permissions, and NetWasm reports every file writable by everyone. Masking group and other
        // write, as Linux's default umask does, keeps a tool that restores modes from making the files world-writable.
        private const UnixFileMode DefaultUMask = UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;

        // Upstream's Windows build: files have no mode there, so it writes rwxr-xr-x.
        private const UnixFileMode DefaultWindowsMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

        // Creates an entry for writing using the specified path and entryName. If this is being called from an async method, FileOptions should contain Asynchronous.
        private TarEntry ConstructEntryForWriting(string fullPath, string entryName, FileOptions fileOptions)
        {
            Debug.Assert(!string.IsNullOrEmpty(fullPath));

            // NetWasm: as upstream's LStat, a missing path throws.
            FileAttributes attributes = File.GetAttributes(fullPath);
            bool isDirectory = (attributes & FileAttributes.Directory) != 0;
            FileSystemInfo info = isDirectory ? new DirectoryInfo(fullPath) : new FileInfo(fullPath);

            // NetWasm: every file reports one link, so TarHardLinkMode.PreserveLink never finds a second one.
            TarEntryType entryType;
            string? linkTarget = null;
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                entryType = TarEntryType.SymbolicLink;
                linkTarget = info.LinkTarget;
            }
            else if (isDirectory)
            {
                entryType = TarEntryType.Directory;
            }
            else
            {
                entryType = TarHelpers.GetRegularFileEntryTypeForFormat(Format);
            }

            TarEntry entry = Format switch
            {
                TarEntryFormat.V7 => new V7TarEntry(entryType, entryName),
                TarEntryFormat.Ustar => new UstarTarEntry(entryType, entryName),
                TarEntryFormat.Pax => new PaxTarEntry(entryType, entryName),
                TarEntryFormat.Gnu => new GnuTarEntry(entryType, entryName),
                _ => throw new InvalidDataException(SR.Format(SR.TarInvalidFormat, Format)),
            };

            // NetWasm: whole seconds, as upstream's stat field.
            entry._header._mTime = TarHelpers.GetDateTimeOffsetFromSecondsSinceEpoch(new DateTimeOffset(info.LastWriteTimeUtc).ToUnixTimeSeconds());
            // We do not set atime and ctime by default because many external tools are unable to read GNU entries
            // that have these fields set to non-zero values. This is because the GNU format writes atime and ctime in the same
            // location where other formats expect the prefix field to be written.
            // If the user wants to set atime and ctime, they can do so by constructing the entry manually from the file and
            // then setting the values.

            // NetWasm: never Windows; the test suite's coverage run builds this file for desktop .NET, which can be, and
            // there it takes the mode upstream's Windows build writes.
            entry._header._mode = (int)(entryType == TarEntryType.SymbolicLink ? SymbolicLinkMode :
                OperatingSystem.IsWindows() ? DefaultWindowsMode : File.GetUnixFileMode(fullPath) & ~DefaultUMask);

            // NetWasm: the effective user owns every entry and has no name; there are no groups.
            entry._header._uid = 0;
            entry._header._uName = string.Empty;
            entry._header._gid = 0;
            entry._header._gName = null;

            if (entry.EntryType == TarEntryType.SymbolicLink)
            {
                entry.LinkName = linkTarget ?? string.Empty;
            }

            if (entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile)
            {
                Debug.Assert(entry._header._dataStream == null);
                entry._header._dataStream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, fileOptions);
            }

            return entry;
        }
    }
}
