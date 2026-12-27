// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace NetWasm.Compiler.ProgramCopies;

internal sealed class CheckedCopier(IFileContentComparer contents) : ICheckedCopier
{
    private static readonly char[] LeadsElsewhere = [':', '*', '?'];
    private static readonly EnumerationOptions Everything = new() { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };

    private readonly IFileContentComparer _contents = contents ?? throw new ArgumentNullException(nameof(contents));

    public IDisposable? Copy(IReadOnlyList<CopiedFile> files, string folder)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentException.ThrowIfNullOrEmpty(folder);
        if (!files.All(static file => IsBelow(file.Name))) return null;
        var held = new HeldFiles();
        try
        {
            // Nothing is written through a link.
            if (!HasOnly(files, folder)) return null;
            foreach (var file in files)
            {
                var path = Path.Combine(folder, file.Name);
                if (!File.Exists(path)) Place(file.Source, path, folder);
                var copy = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                held.Files.Add(copy);
                using var source = new FileStream(file.Source, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                if (!_contents.Equal(copy, source)) return Release(held);
            }
            // After they are held, so that no link takes the place of one.
            return HasOnly(files, folder) ? held : Release(held);
        }
        catch
        {
            held.Dispose();
            throw;
        }
    }

    // Written whole under a name of its own and then renamed. Another process may have done the same meanwhile, and its file is compared too.
    private static void Place(string source, string path, string folder)
    {
        var unfinished = Path.Combine(folder, RandomNumberGenerator.GetHexString(CopyName.Length, lowercase: true) + CopyName.Unfinished);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(source, unfinished);
            File.Move(unfinished, path);
        }
        catch (IOException) when (File.Exists(path))
        {
        }
        finally
        {
            File.Delete(unfinished);
        }
    }

    private static bool HasOnly(IReadOnlyList<CopiedFile> files, string folder)
    {
        var expected = files.SelectMany(static file => WithItsFolders(file.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new DirectoryInfo(folder).EnumerateFileSystemInfos("*", Everything).All(found =>
            // Another process may be renaming one just now, so nothing more is asked about it.
            found is FileInfo && new CopyName(found.Name).IsUnfinished ||
            !found.Attributes.HasFlag(FileAttributes.ReparsePoint) && expected.Contains(Path.GetRelativePath(folder, found.FullName)));
    }

    private static IEnumerable<string> WithItsFolders(string name)
    {
        for (var path = Path.Combine(name.Split('/', '\\')); path.Length > 0; path = Path.GetDirectoryName(path)!) yield return path;
    }

    private static bool IsBelow(string name) =>
        !string.IsNullOrEmpty(name) && !Path.IsPathRooted(name) && name.IndexOfAny(LeadsElsewhere) < 0 &&
        name.Split('/', '\\').All(static part => part.Trim(' ', '.').Length > 0);

    private static HeldFiles? Release(HeldFiles held)
    {
        held.Dispose();
        return null;
    }

    private sealed class HeldFiles : IDisposable
    {
        public List<FileStream> Files { get; } = [];

        public void Dispose()
        {
            foreach (var file in Files) file.Dispose();
        }
    }
}
