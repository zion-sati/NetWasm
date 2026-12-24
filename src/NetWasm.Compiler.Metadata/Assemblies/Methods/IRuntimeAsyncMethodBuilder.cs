// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

// Builds the methods beside a runtime async method: the one that runs its lowered body, and its resumer.
internal interface IRuntimeAsyncMethodBuilder
{
    ImmutableArray<MethodDefinitionModel> Build(MethodDefinitionModel method);
}
