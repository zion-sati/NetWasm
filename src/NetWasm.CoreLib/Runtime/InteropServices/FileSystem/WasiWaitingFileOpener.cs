// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.Concurrency;
using System.Runtime.InteropServices.WebAssembly;
using System.Threading;
using System.Threading.Tasks;

namespace System.Runtime.InteropServices.FileSystem;

// The opener's own rules decide what to ask the host and what its answers mean: it runs once over a call that only starts,
// and, when the host has answered, once more over the answers.
internal sealed class WasiWaitingFileOpener(
    IWasiFileOpenerFactory openers,
    IWasiOpenAtStarter openAt,
    IWasiStatStarter stat,
    IWasiDescriptorDropCall drop,
    ISubtaskStateWaiter subtasks) : IWaitingFileOpener
{
    private readonly IWasiFileOpenerFactory _openers = openers ?? throw new ArgumentNullException(nameof(openers));
    private readonly IWasiOpenAtStarter _openAt = openAt ?? throw new ArgumentNullException(nameof(openAt));
    private readonly IWasiStatStarter _stat = stat ?? throw new ArgumentNullException(nameof(stat));
    private readonly IWasiDescriptorDropCall _drop = drop ?? throw new ArgumentNullException(nameof(drop));
    private readonly ISubtaskStateWaiter _subtasks = subtasks ?? throw new ArgumentNullException(nameof(subtasks));

    public async Task OpenAsync(FileOpening opening, CancellationToken cancellationToken)
    {
        var starting = new StartingOpenAt(_openAt);
        var answers = new Answers();
        Open(opening, starting, answers);
        if (starting.Started is not { } openAt)
        {
            return;
        }

        var state = await _subtasks.WaitAsync(openAt.Status, cancellationToken).ConfigureAwait(false);
        using (openAt)
        {
            SubtaskStateWaiter.ThrowUnlessReturned(state, cancellationToken);
            answers.SetOpened(openAt);
        }

        if (answers.IsOpen)
        {
            try
            {
                var stat = _stat.Start(answers.Descriptor);
                state = await _subtasks.WaitAsync(stat.Status, cancellationToken).ConfigureAwait(false);
                using (stat)
                {
                    SubtaskStateWaiter.ThrowUnlessReturned(state, cancellationToken);
                    answers.SetStatus(stat);
                }
            }
            catch
            {
                _drop.Drop(answers.Descriptor);
                throw;
            }
        }

        Open(opening, answers, answers);
        opening.Length = answers.Length;
    }

    private void Open(FileOpening opening, IWasiOpenAtCall openAt, IWasiStatCall stat)
    {
        opening.Error = _openers.Create(openAt, stat).Open(opening.Path, opening.Mode, opening.Access, opening.Options, out var file);
        opening.File = file;
    }

    // It has no answer yet, so it reports an error, which ends the opener's first run.
    private sealed class StartingOpenAt(IWasiOpenAtStarter openAt) : IWasiOpenAtCall
    {
        internal IStartedOpenAt? Started { get; private set; }

        public FileSystemError OpenAt(int directory, string path, byte openFlags, byte descriptorFlags, out int descriptor)
        {
            Started = openAt.Start(directory, path, openFlags, descriptorFlags);
            descriptor = 0;
            return FileSystemError.IOError;
        }
    }

    // What the host answered.
    private sealed class Answers : IWasiOpenAtCall, IWasiStatCall
    {
        private FileSystemError _openError;
        private FileSystemError _statError;
        private FileSystemEntryStatus _status;
        private int _descriptor;

        internal bool IsOpen => _openError == FileSystemError.None;

        internal int Descriptor => _descriptor;

        internal long Length => _status.Length;

        internal void SetOpened(IStartedOpenAt call) => _openError = call.Read(out _descriptor);

        internal void SetStatus(IStartedStat call) => _statError = call.Read(out _status);

        public FileSystemError OpenAt(int directory, string path, byte openFlags, byte descriptorFlags, out int descriptor)
        {
            descriptor = _descriptor;
            return _openError;
        }

        public FileSystemError Stat(int descriptor, out FileSystemEntryStatus status)
        {
            status = _status;
            return _statError;
        }
    }
}
