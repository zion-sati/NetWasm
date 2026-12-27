// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Threading;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Outlines;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Sessions;

/// <summary>Avalonia's step is the only one that may change the assembly after the C# compiler.</summary>
internal sealed class BuiltAssemblyReader(IXamlTaskRunner tasks, IAssemblyOutliner outliner, IRewrittenAssemblyReader reader) : IBuiltAssemblyReader
{
    private readonly IXamlTaskRunner _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
    private readonly IAssemblyOutliner _outliner = outliner ?? throw new ArgumentNullException(nameof(outliner));
    private readonly IRewrittenAssemblyReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));

    public RewrittenAssembly Read(SessionNote note, EmittedAssembly output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(note);
        ArgumentNullException.ThrowIfNull(output);
        var built = new EmittedAssembly([.. File.ReadAllBytes(note.Assembly)], [.. File.ReadAllBytes(Path.ChangeExtension(note.Assembly, ".pdb"))], []);
        if (note.XamlTask is not { } task)
        {
            if (!built.Assembly.AsSpan().SequenceEqual(output.Assembly.AsSpan()) || !built.Symbols.AsSpan().SequenceEqual(output.Symbols.AsSpan()))
                throw new NoFastEditsException("A later step of the build changes the program's assembly.");
        }
        // Not by the bytes: Mono.Cecil writes the time and the path into them.
        else if (Outline(built).FindDifference(Outline(_tasks.Run(note.Build, task, output, cancellationToken))) is { } difference)
        {
            throw new NoFastEditsException($"The build makes something else of the program's assembly than Avalonia's step alone: {difference}.");
        }
        return _reader.Read(output, built);
    }

    private AssemblyOutline Outline(EmittedAssembly assembly) => _outliner.Outline(assembly.Assembly, assembly.Symbols);
}
