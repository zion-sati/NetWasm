// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Catalogs;

public interface IWitInterfaceFunctionBuilder
{
    // The functions an interface declares, by name, each with the identities of its parameter and result types.
    ImmutableArray<WitInterfaceFunction> Build(WitDocument document, WitInterface definition, string specifier);
}
