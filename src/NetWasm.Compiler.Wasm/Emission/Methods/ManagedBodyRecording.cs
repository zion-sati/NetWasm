// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

/// <summary>What a worker records of the method it emits, for its compiled unit: its queries, and what it takes of the program's numbers.</summary>
internal sealed record ManagedBodyRecording(UnitDependencyLog Dependencies, IntegerConstantLog Integers, NumberOrderLog Orders);
