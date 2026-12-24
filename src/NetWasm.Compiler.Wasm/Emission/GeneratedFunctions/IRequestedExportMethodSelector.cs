// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IRequestedExportMethodSelector
{
    // Each requested export's method instance, by export name. A method has one that is not constructed; none or several
    // is a compiler fault.
    ImmutableDictionary<string, MethodInstanceModel> Select(
        IReadOnlyDictionary<string, EntityKey> requestedExports,
        IReadOnlyDictionary<string, MethodInstanceModel> methodInstances);
}
