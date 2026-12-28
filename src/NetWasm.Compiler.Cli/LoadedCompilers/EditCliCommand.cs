// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.IO;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Compiles an edit that no build has made (-edit), and leaves every other compile to the command it stands before. Nothing
/// else compiles an edit of this project meanwhile, and a build waits until it has ended.
/// </summary>
internal sealed class EditCliCommand(ICompilerCliCommand builds, IFileLocker locks, ILockGuardFactory guards, IEditCompiler edits) : ICompilerCliCommand
{
    // The exit code of an edit that does not count. Unless whoever asked did not want it, a build has to make it.
    public const int NotKept = 3;
    // In the folder of the project's edits.
    public const string LockName = "nwc.lock";

    // The nwc of the edit before may still write its files.
    private static readonly TimeSpan Before = TimeSpan.FromSeconds(10);
    // Windows refuses a file for a moment.
    private static readonly TimeSpan Moment = TimeSpan.FromSeconds(1);

    private readonly ICompilerCliCommand _builds = builds ?? throw new ArgumentNullException(nameof(builds));
    private readonly IFileLocker _locks = locks ?? throw new ArgumentNullException(nameof(locks));
    private readonly ILockGuardFactory _guards = guards ?? throw new ArgumentNullException(nameof(guards));
    private readonly IEditCompiler _edits = edits ?? throw new ArgumentNullException(nameof(edits));

    public string Name => _builds.Name;

    public FrozenSet<string> Options => _builds.Options;

    public int Run(NwcArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        // Without the file of a loaded compiler nobody waits for a word either: a loaded compiler does its own compile so.
        if (CompileCliOptions.Parse(arguments).Edit is not { } edit || arguments.Single(LoadedCompilerOptions.Note) is not { } note) return _builds.Run(arguments);
        var server = LoadedCompilerOptions.ServerOf(arguments);
        if (!LoadedCompilerOptions.MayServe(arguments)) return NotKept;
        using var taken = Lock(Path.Combine(edit.Folder, LockName), Before);
        if (taken is null) return NotKept;
        // A build that writes the project's files has this one, and need not know of edits.
        using var project = Lock(ProjectTaker.LockOf(note), Moment);
        if (project is null) return NotKept;
        try
        {
            return _edits.Compile(arguments, note, server, _guards.Create(taken)) ? 0 : NotKept;
        }
        catch (LoadedCompilerReplacedException)
        {
            return NotKept;
        }
    }

    private IFileLock? Lock(string path, TimeSpan limit)
    {
        try
        {
            return _locks.Lock(path, limit);
        }
        // It is another user's, who had the edit before, or its folder is gone.
        catch (Exception exception) when (exception is DirectoryNotFoundException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
