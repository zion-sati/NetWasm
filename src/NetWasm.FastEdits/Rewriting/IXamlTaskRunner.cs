// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.HandOvers;

namespace NetWasm.FastEdits.Rewriting;

internal interface IXamlTaskRunner
{
    // What the task makes of the C# compiler's output. Fails with a NoFastEditsException if the task fails.
    EmittedAssembly Run(EditBuild build, XamlTask task, EmittedAssembly source, CancellationToken cancellationToken);
}
