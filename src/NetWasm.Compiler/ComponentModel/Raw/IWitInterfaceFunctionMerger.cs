// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Catalogs;

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IWitInterfaceFunctionMerger
{
    // The functions of both, each interface function once and ordered by interface then name; the same function
    // declared differently by the two is a contract error.
    ImmutableArray<WitInterfaceFunction> Merge(
        ImmutableArray<WitInterfaceFunction> application,
        ImmutableArray<WitInterfaceFunction> runtime);
}
