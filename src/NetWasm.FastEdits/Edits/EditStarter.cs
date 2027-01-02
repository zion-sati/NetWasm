// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;
using System.Threading.Tasks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Diagnostics;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Edits;

/// <summary>Runs the C# compiler and the analyzers side by side, and waits only for the first.</summary>
internal sealed class EditStarter(IGeneratorRunner generators, IAssemblyEmitter emitter, IEditFinder finder) : IEditStarter
{
    private readonly IGeneratorRunner _generators = generators ?? throw new ArgumentNullException(nameof(generators));
    private readonly IAssemblyEmitter _emitter = emitter ?? throw new ArgumentNullException(nameof(emitter));
    private readonly IEditFinder _finder = finder ?? throw new ArgumentNullException(nameof(finder));

    public async Task<StartedEdit> StartAsync(ProjectSources sources, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var generated = _generators.Run(sources.Project);
        var output = Task.Run(() => _emitter.Emit(generated, cancellationToken), cancellationToken);
        var findings = Task.Run(() => _finder.FindAsync(generated, output, cancellationToken), cancellationToken);
        return new(sources with { Project = generated.Project }, await output.ConfigureAwait(false), findings);
    }
}
