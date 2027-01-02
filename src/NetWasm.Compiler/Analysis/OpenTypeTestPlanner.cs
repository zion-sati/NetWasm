// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// In a program a patch may add types to (ProgramTypesPolicy.Open), no type test knows every type that passes it: none
// has a site, and one without a site asks the runtime.
internal sealed class OpenTypeTestPlanner : ITypeTestPlanner
{
    public ImmutableDictionary<string, TypeTestSiteModel> Build(
        IEnumerable<ManagedMethodBody> methods,
        IEnumerable<CliTypeIdentity> allocatedTypes) => ImmutableDictionary<string, TypeTestSiteModel>.Empty;
}
