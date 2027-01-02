// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Nwc;
using NetWasm.FastEdits.Placing;

namespace NetWasm.FastEdits.HandOvers;

/// <summary>
/// Gives an edit to nwc and its patch to the page while no build writes. A build deletes the note and then waits for the lock, so
/// one of the two sees the other, whichever comes first.
/// </summary>
internal sealed class EditHandOver(
    IFileLocker locks,
    IInputChecker inputs,
    IEditFolderWriter folders,
    IEditFolderCleaner cleaner,
    INwcRunner nwc,
    IEditPlacementPlanner planner,
    IEditPlacer placer) : IEditHandOver
{
    // A build has it only while it starts. It waits longer for an edit, and fails if the edit does not end.
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly IFileLocker _locks = locks ?? throw new ArgumentNullException(nameof(locks));
    private readonly IInputChecker _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly IEditFolderWriter _folders = folders ?? throw new ArgumentNullException(nameof(folders));
    private readonly IEditFolderCleaner _cleaner = cleaner ?? throw new ArgumentNullException(nameof(cleaner));
    private readonly INwcRunner _nwc = nwc ?? throw new ArgumentNullException(nameof(nwc));
    private readonly IEditPlacementPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IEditPlacer _placer = placer ?? throw new ArgumentNullException(nameof(placer));

    public async Task<ImmutableArray<string>?> HandOverAsync(EditBuild build, EmittedAssembly assembly, Func<Task<bool>> mayPlace, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(mayPlace);
        using var taken = _locks.Lock(Path.Combine(build.Folder, EditLockNames.Edit), Limit) ?? throw new BuildNeededException("Another process holds the lock of the edits.");
        _inputs.Check(build.Note);
        var name = _folders.Write(build, assembly);
        var folder = Path.Combine(build.Folder, name);
        var isPlaced = false;
        try
        {
            var lines = await _nwc.RunAsync(build.Nwc, name, PlaceAsync, cancellationToken).ConfigureAwait(false);
            // The edit that the page has stays, which tells the next build to run nwc.
            if (isPlaced) CleanUp(build.Folder, name);
            return lines;
        }
        finally
        {
            // One that the page does not get leaves nothing, also if it was stopped: its names alone can be 100 MB.
            if (!isPlaced) Directory.Delete(folder, recursive: true);
        }

        // The page has the edit. The next edit or build removes what is still in use.
        void CleanUp(string edits, string shown)
        {
            try
            {
                _cleaner.Clean(edits, shown);
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
            {
            }
        }

        async Task<bool> PlaceAsync()
        {
            var placement = _planner.Plan(folder, build.Site);
            if (!await mayPlace().ConfigureAwait(false)) return false;
            // Whoever deletes the lock's file can have a lock too.
            if (!taken.Holds()) throw new BuildNeededException("The lock of the edits is gone.");
            _inputs.Check(build.Note);
            // Even if only a part of it gets there.
            isPlaced = true;
            _placer.Place(placement);
            return true;
        }
    }
}
