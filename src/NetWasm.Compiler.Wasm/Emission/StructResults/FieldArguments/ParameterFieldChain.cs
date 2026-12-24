// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

// The field loads an argument's address goes to, and the index of the last of them.
internal sealed record ParameterFieldChain(ImmutableArray<ParameterFieldLoad> Loads, int Last);
