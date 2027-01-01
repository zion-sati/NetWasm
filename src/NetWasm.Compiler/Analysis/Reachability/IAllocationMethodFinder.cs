// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability;

internal interface IAllocationMethodFinder
{
    // The method that code allocating an object of this type calls, or null where the runtime allocates it.
    MethodInstanceModel? Find(CliTypeIdentity type);
}
