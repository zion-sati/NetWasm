// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

/// <summary>The filters that an edit adds to the running program.</summary>
/// <param name="Filters">Each with its number, in the order of their functions.</param>
/// <param name="FirstFunction">The index of the first one's function. The others follow it.</param>
/// <param name="Earlier">The index of the function that answers for the filters the program has.</param>
internal sealed record AddedFilters(ImmutableArray<FilterFunclet> Filters, int FirstFunction, int Earlier);
