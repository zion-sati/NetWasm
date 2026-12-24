// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

// Each argument's first Wasm parameter (-1 for one passed by its fields), and the arguments passed by their fields.
internal sealed record FieldArgumentLayout(ImmutableArray<int> ArgumentParameters, ImmutableDictionary<int, FieldArgument> Arguments);
