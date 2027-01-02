// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IMakeableTypeFinder
{
    // The class types some body makes objects of with newobj: they are receivers only once one runs.
    IReadOnlySet<CliTypeIdentity> Find(IEnumerable<ManagedMethodBody> bodies);
}
