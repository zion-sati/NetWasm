// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.HandOvers;

internal interface IEditHandOver
{
    // Has nwc compile the assembly, and gives the page the patch if it may by then. The result is what nwc prints, or null if
    // it may not. Fails with a BuildNeededException if a build has to do it.
    Task<ImmutableArray<string>?> HandOverAsync(EditBuild build, EmittedAssembly assembly, Func<Task<bool>> mayPlace, CancellationToken cancellationToken);
}
