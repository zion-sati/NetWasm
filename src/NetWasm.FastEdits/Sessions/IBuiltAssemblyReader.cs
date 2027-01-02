// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Sessions;

internal interface IBuiltAssemblyReader
{
    // The assembly that the build gave nwc. Fails with a NoFastEditsException if we make another one of the C# compiler's output.
    RewrittenAssembly Read(SessionNote note, EmittedAssembly output, CancellationToken cancellationToken);
}
