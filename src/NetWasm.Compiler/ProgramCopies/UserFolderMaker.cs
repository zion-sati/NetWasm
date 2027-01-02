// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.ProgramCopies;

internal sealed class UserFolderMaker(string userFolder, ILocalFolderChecker disks, IClosedFolderCreator folders, IClosedFolderChecker closed) : IUserFolderMaker
{
    private readonly string _userFolder = userFolder ?? throw new ArgumentNullException(nameof(userFolder));
    private readonly ILocalFolderChecker _disks = disks ?? throw new ArgumentNullException(nameof(disks));
    private readonly IClosedFolderCreator _folders = folders ?? throw new ArgumentNullException(nameof(folders));
    private readonly IClosedFolderChecker _closed = closed ?? throw new ArgumentNullException(nameof(closed));

    public bool Make(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        try
        {
            // .NET gives "" for one that is missing.
            if (_userFolder.Length == 0 || !_disks.Check(_userFolder)) return false;
            var names = Path.GetRelativePath(_userFolder, folder).Split(Path.DirectorySeparatorChar);
            if (names[0] is ".." or "." || Path.IsPathRooted(names[0])) return false;
            var path = _userFolder;
            foreach (var name in names[..^1])
            {
                path = Path.Combine(path, name);
                // Others of our folders are there too, with the list of the user's own folder.
                if (IsLink(Directory.CreateDirectory(path))) return false;
            }
            var made = new DirectoryInfo(folder);
            if (!made.Exists) _folders.Create(made);
            made.Refresh();
            return !IsLink(made) && _closed.Check(made);
        }
        // A drive without access lists and an error that Windows alone knows have exceptions of their own.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool IsLink(DirectoryInfo folder) => folder.Attributes.HasFlag(FileAttributes.ReparsePoint);
}
