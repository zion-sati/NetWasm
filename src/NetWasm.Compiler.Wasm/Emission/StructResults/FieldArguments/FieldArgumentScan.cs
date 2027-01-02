// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

// What a scan of an argument's uses needs of the method: the shape it returns, the value locals in lanes or promoted, the
// stores another plan emits, and whether it has filters, which read their captures from the parent's frame.
internal sealed record FieldArgumentScan(
    StructuredMethod Method,
    StructResultShape? ReturnShape,
    IReadOnlySet<int> LaneLocals,
    IReadOnlySet<int> OwnedStores,
    bool HasFilters);
