// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ProgramCopies;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Starts nwc from a copy in the user's own folder, one for each version. On Windows the file of a program that runs can't be
/// deleted, and one in the package folder would keep NuGet from clearing it.
/// </summary>
internal sealed class CopiedProgramPlacer(
    string userFolder,
    ITextListDigester digests,
    IUserFolderMaker folders,
    ICheckedCopier copier,
    IUnusedCopyRemover unused) : IProgramPlacer
{
    private readonly string _parent = Path.Combine(userFolder ?? throw new ArgumentNullException(nameof(userFolder)), "NetWasm", "nwc");
    private readonly ITextListDigester _digests = digests ?? throw new ArgumentNullException(nameof(digests));
    private readonly IUserFolderMaker _folders = folders ?? throw new ArgumentNullException(nameof(folders));
    private readonly ICheckedCopier _copier = copier ?? throw new ArgumentNullException(nameof(copier));
    private readonly IUnusedCopyRemover _unused = unused ?? throw new ArgumentNullException(nameof(unused));

    public PlacedProgram? Place(CompilerProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        // .NET's own program, which runs a small nwc, is not in a package. nwc's files are then in use where they are.
        if (!program.Arguments.IsEmpty) return new(program, null);
        var original = new FileInfo(program.Path);
        var digest = _digests.Digest([original.FullName, $"{original.Length}", $"{original.LastWriteTimeUtc.Ticks}"])[..CopyName.Length];
        var folder = Path.Combine(_parent, digest);
        if (!_folders.Make(folder)) return null;
        CopiedFile[] files = [new(original.FullName, original.Name), .. Directory.EnumerateFiles(program.Folder, "*.dll").Select(static library => new CopiedFile(library, Path.GetFileName(library)))];
        if (_copier.Copy(files, folder) is not { } hold)
        {
            _unused.Remove(_parent, original.Name, except: null);
            throw new InvalidOperationException($"The copy of nwc in '{folder}' is not the same as '{original.FullName}'. The next build makes a new one.");
        }
        try
        {
            _unused.Remove(_parent, original.Name, digest);
        }
        catch
        {
            hold.Dispose();
            throw;
        }
        return new(program with { Path = Path.Combine(folder, original.Name), Folder = folder }, hold);
    }
}
