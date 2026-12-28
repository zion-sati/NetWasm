// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface ICreatingMethodFinder
{
    // The methods that create objects themselves (MethodInstanceModel.CreatesOnly), each with the types it creates.
    IEnumerable<CreatingMethod> Find(IReadOnlyList<ManagedMethodBody> bodies);
}

// A method and the types of the objects it creates before it runs their constructors' code, each once.
internal sealed record CreatingMethod(ManagedMethodBody Method, ImmutableArray<CliTypeIdentity> Types);
