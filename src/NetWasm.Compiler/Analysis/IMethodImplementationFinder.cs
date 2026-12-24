// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IMethodImplementationFinder
{
    // The bodies a type's method implementations give the request's declaration at the call's signature.
    ImmutableArray<MethodDefinitionModel> Find(CliTypeIdentity implementationType, ConstrainedCallTargetRequest request);
}
