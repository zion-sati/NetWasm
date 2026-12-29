// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.HandOvers;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>
/// Without a step after the C# compiler its output is the program, whatever changed in it. With Avalonia's step the quick way comes
/// first, and what it leaves the task itself does, as in a build.
/// </summary>
internal sealed class ProgramMaker(IQuickRewriter rewriter, IXamlTaskRunner tasks, IRewrittenAssemblyReader reader) : IProgramMaker
{
    private readonly IQuickRewriter _rewriter = rewriter ?? throw new ArgumentNullException(nameof(rewriter));
    private readonly IXamlTaskRunner _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
    private readonly IRewrittenAssemblyReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));

    public MadeProgram Make(EditBuild build, XamlTask? task, RewrittenAssembly last, EmittedAssembly output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(output);
        if (task is null) return new(output, last);
        try
        {
            return new(_rewriter.Rewrite(last, output), last);
        }
        catch (BuildNeededException)
        {
            var result = Run(build, task, output, cancellationToken);
            return new(result, _reader.Read(output, result));
        }
    }

    private EmittedAssembly Run(EditBuild build, XamlTask task, EmittedAssembly output, CancellationToken cancellationToken)
    {
        try
        {
            return _tasks.Run(build, task, output, cancellationToken);
        }
        // It did not fail for the last build. A build shows the errors where the user looks for them.
        catch (NoFastEditsException failure)
        {
            throw new BuildNeededException(failure.Message);
        }
    }
}
