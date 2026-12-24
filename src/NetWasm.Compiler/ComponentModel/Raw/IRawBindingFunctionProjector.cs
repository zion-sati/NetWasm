// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Catalogs;

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IRawBindingFunctionProjector
{
    // The WIT function of each callable import a plan binds, named by its deployment interface and formatted as WIT.
    ImmutableArray<WitInterfaceFunction> Project(RawValidatedBindingPlan plan);
}
