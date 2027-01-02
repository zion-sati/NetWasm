// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Outlines;

namespace NetWasm.FastEdits.Rewriting;

internal interface IMethodReplacer
{
    // The last output with the bodies of the changed methods, and the lines of those that only moved.
    EmittedAssembly Replace(RewrittenAssembly last, EmittedAssembly source, AssemblyOutline outline, FrozenSet<string> changed, FrozenSet<string> moved);
}
