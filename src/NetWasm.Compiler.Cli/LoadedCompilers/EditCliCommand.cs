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
internal sealed class EditCliCommand(ICompilerCliCommand builds, IFileLocker locks, IEditCompiler edits) : ICompilerCliCommand
{
    // The exit code of an edit that does not count. Unless whoever asked did not want it, a build has to make it.
    public const int NotKept = 3;
    // In the folder of the project's edits.
    public const string LockName = "nwc.lock";

    // The nwc of the edit before may still write its files.
    private static readonly TimeSpan Before = TimeSpan.FromSeconds(10);

    private readonly ICompilerCliCommand _builds = builds ?? throw new ArgumentNullException(nameof(builds));
    private readonly IFileLocker _locks = locks ?? throw new ArgumentNullException(nameof(locks));
    private readonly IEditCompiler _edits = edits ?? throw new ArgumentNullException(nameof(edits));

    public string Name => _builds.Name;

    public FrozenSet<string> Options => _builds.Options;

    public int Run(NwcArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var options = new NwcOptionValues(arguments);
        // Without the file of a loaded compiler nobody waits for a word either: a loaded compiler does its own compile so.
        if (CompileCliOptions.Parse(arguments).Edit is not { } edit || options.Single(LoadedCompilerOptions.Note) is not { } note) return _builds.Run(arguments);
        var server = LoadedCompilerOptions.ServerOf(options);
        if (!LoadedCompilerOptions.MayServe(arguments)) return NotKept;
        using var taken = _locks.Lock(Path.Combine(edit.Folder, LockName), Before);
        if (taken is null) return NotKept;
        try
        {
            return _edits.Compile(arguments, note, server, new ProjectFilesGuard(new LockLostCondition(taken))) ? 0 : NotKept;
        }
        catch (LoadedCompilerReplacedException)
        {
            return NotKept;
        }
    }
}
