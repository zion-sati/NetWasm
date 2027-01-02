// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading;
using System.Threading.Tasks;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Diagnostics;

internal interface IEditFinder
{
    // It works while the assembly is still being made.
    Task<EditFindings> FindAsync(GeneratedProject project, Task<EmittedAssembly> emitted, CancellationToken cancellationToken);
}
