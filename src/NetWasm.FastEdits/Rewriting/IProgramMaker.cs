// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.HandOvers;

namespace NetWasm.FastEdits.Rewriting;

internal interface IProgramMaker
{
    // What a build would make of the C# compiler's output, and what the next edit can start from.
    MadeProgram Make(EditBuild build, XamlTask? task, RewrittenAssembly last, EmittedAssembly output, CancellationToken cancellationToken);
}
