// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm adaptation: WASI has no permissions. NetWasm ignores a create mode and fails chmod with ENOTSUP, so
// File.SetUnixFileMode throws. Directories are created without applying the entry's mode, and no modes are deferred
// for read-only directories: what upstream's Windows build does. Upstream's umask probe goes with them.
// WASI has no inode numbers either, so FileId is NetWasm's own: see its comment.

using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace System.Formats.Tar
{
    // Identifies a file while the links of an archive are deferred. Upstream compares device and inode numbers. Without
    // them, a deferred link's placeholder holds a random token, and the token identifies it. A path would not do: two
    // spellings of one path can name the same file on the host (letter case, Unicode normalization), and a placeholder
    // that is not recognized is not checked as the link it becomes. Everything else is identified by its path.
    internal readonly struct FileId : IEquatable<FileId>
    {
        private readonly string? _path;
        private readonly Guid _token;

        internal FileId(string path) => _path = path;

        internal FileId(Guid token) => _token = token;

        public bool Equals(FileId other) => _token == other._token && string.Equals(_path, other._path, StringComparison.Ordinal);
        public override bool Equals(object? obj) => obj is FileId other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(_token, _path);
    }

    internal static partial class TarHelpers
    {
        internal static SortedDictionary<string, UnixFileMode>? CreatePendingModesDictionary()
            => null;

#pragma warning disable IDE0060
        internal static void CreateDirectory(string fullPath, UnixFileMode? mode, SortedDictionary<string, UnixFileMode>? pendingModes)
            => Directory.CreateDirectory(fullPath);
#pragma warning restore IDE0060

        internal static void SetPendingModes(SortedDictionary<string, UnixFileMode>? pendingModes)
            => Debug.Assert(pendingModes is null);

        // Upstream calls this for a placeholder it has just created, still empty, so this is where the token goes in.
        internal static FileId GetFileId(string filePath)
        {
            Guid token = Guid.NewGuid();
            File.WriteAllBytes(filePath, token.ToByteArray());
            return new FileId(token);
        }

        internal static bool TryGetPathInfo(string path, out FileId fileId, out bool isSymlink)
        {
            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(path);
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                fileId = default;
                isSymlink = false;
                return false;
            }

            isSymlink = (attributes & FileAttributes.ReparsePoint) != 0;
            bool isFile = (attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0;
            fileId = isFile && TryReadToken(path, out Guid token) ? new FileId(token) : new FileId(path);
            return true;
        }

        // An archive cannot forge a placeholder: it would have to contain a token made during its own extraction.
        private static bool TryReadToken(string path, out Guid token)
        {
            const int TokenSize = 16;
            if (new FileInfo(path).Length != TokenSize)
            {
                token = default;
                return false;
            }

            token = new Guid(File.ReadAllBytes(path));
            return true;
        }
    }
}
