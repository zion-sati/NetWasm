// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Diagnostics;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Edits;

/// <summary>
/// Takes an edit from the files to the page. What was compiled is placed only if the files are still the same then, and only
/// without an error. An error or a need for a build counts only then too: a program that saves a file may have emptied it first.
/// </summary>
internal sealed class EditRunner(
    IInputChecker inputs,
    ISourceFinder finder,
    ISourceRefresher sources,
    IEditStarter starter,
    IProgramMaker programs,
    ILibraryChecker libraries,
    IEditHandOver handOver,
    IDiagnosticFormatter formatter) : IEditRunner
{
    private readonly IInputChecker _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly ISourceFinder _finder = finder ?? throw new ArgumentNullException(nameof(finder));
    private readonly ISourceRefresher _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly IEditStarter _starter = starter ?? throw new ArgumentNullException(nameof(starter));
    private readonly IProgramMaker _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    private readonly ILibraryChecker _libraries = libraries ?? throw new ArgumentNullException(nameof(libraries));
    private readonly IEditHandOver _handOver = handOver ?? throw new ArgumentNullException(nameof(handOver));
    private readonly IDiagnosticFormatter _formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));

    public async Task<EditResult> RunAsync(SessionState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        var before = state.Sources.Project;
        if (state.HasOtherFiles) state = await FindSourcesAsync(state, cancellationToken).ConfigureAwait(false);
        while (true)
        {
            _inputs.Check(state.Inputs);
            ProjectSources read;
            try
            {
                read = _sources.Refresh(state.Sources, cancellationToken);
            }
            catch (OtherSourcesException others)
            {
                var found = await FindSourcesAsync(state, cancellationToken).ConfigureAwait(false);
                // The project names a file that is not there.
                if (ReferenceEquals(found.Sources, state.Sources)) throw new BuildNeededException(others.Message);
                state = found;
                continue;
            }
            if (ReferenceEquals(read.Project, before)) return new(state with { Sources = read }, EditOutcome.Nothing, []);
            if (await TryAsync(state, read, cancellationToken).ConfigureAwait(false) is { } result) return result;
        }
    }

    private async Task<SessionState> FindSourcesAsync(SessionState state, CancellationToken cancellationToken)
    {
        var (sources, inputs) = await _finder.FindAsync(state.Build.Evaluation, state.Sources, state.Inputs, cancellationToken).ConfigureAwait(false);
        return state with { Sources = sources, Inputs = inputs, HasOtherFiles = false };
    }

    // Null if a file changed meanwhile.
    private async Task<EditResult?> TryAsync(SessionState state, ProjectSources read, CancellationToken cancellationToken)
    {
        var edit = await _starter.StartAsync(read, cancellationToken).ConfigureAwait(false);
        var now = state with { Sources = edit.Sources };
        if (edit.Output.Assembly.IsEmpty || edit.Output.Assembly.AsSpan().SequenceEqual(state.Shown.Assembly.AsSpan()))
        {
            var found = await edit.Findings.ConfigureAwait(false);
            if (IsChanged()) return null;
            if (edit.Output.Assembly.IsEmpty && !found.HasErrors) throw new BuildNeededException("The C# compiler gave neither an assembly nor an error.");
            return new(now, found.HasErrors ? EditOutcome.Held : EditOutcome.Shown, Lines(found));
        }
        var findings = new EditFindings([]);
        var isChanged = false;
        try
        {
            var program = _programs.Make(state.Build, state.XamlTask, state.Last, edit.Output, cancellationToken);
            _libraries.Check(state.Built, program.Assembly);
            var printed = await _handOver.HandOverAsync(state.Build, program.Assembly, MayPlaceAsync, cancellationToken).ConfigureAwait(false);
            if (isChanged) return null;
            return printed is { } lines
                ? new(now with { Last = program.Last, Shown = edit.Output }, EditOutcome.Placed, [.. Lines(findings), .. lines])
                : new(now, EditOutcome.Held, Lines(findings));
        }
        catch (BuildNeededException)
        {
            // A build would find the same error and fail, and leave the session without fast edits.
            findings = await edit.Findings.ConfigureAwait(false);
            if (IsChanged()) return null;
            if (!findings.HasErrors) throw;
            return new(now, EditOutcome.Held, Lines(findings));
        }

        async Task<bool> MayPlaceAsync()
        {
            findings = await edit.Findings.ConfigureAwait(false);
            // The files come last, since the analyzers take their time.
            isChanged = IsChanged();
            return !isChanged && !findings.HasErrors;
        }

        bool IsChanged()
        {
            try
            {
                _inputs.Check(state.Inputs);
                var again = _sources.Refresh(edit.Sources, cancellationToken);
                now = state with { Sources = again };
                return !ReferenceEquals(again.Project, edit.Sources.Project);
            }
            catch (Exception failure) when (failure is BuildNeededException or OtherSourcesException)
            {
                // The next round says so.
                return true;
            }
        }
    }

    private ImmutableArray<string> Lines(EditFindings findings) => [.. findings.Shown.Select(_formatter.Format)];
}
