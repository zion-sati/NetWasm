// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public enum WasmPlaceSource
{
    // Every copy has the same value, which the shared body keeps.
    Body,
    // The copy hands the constant over as a parameter.
    Parameter,
    // The copy's callee stands in the function table, at this distance from the slot the copy hands over.
    Table,
}

// Where the shared body takes a place's value from: Index counts the constant parameters or the callees.
public readonly record struct WasmPlaceValue(WasmPlaceSource Source, int Index);

/// <summary>
/// One body for several similar functions. Each copy keeps its index and calls the shared body with its own arguments,
/// then the table slot of the first of its callees that differ, if any do, then its constants that differ.
/// </summary>
/// <param name="Copied">The functions.</param>
/// <param name="ParameterCount">How many parameters each of them has.</param>
/// <param name="Values">The source of each place's value, in the places' order.</param>
/// <param name="Constants">For each constant parameter, a place that holds its value in every copy.</param>
/// <param name="Callees">For each callee in the table, a place that names it in every copy.</param>
public sealed record WasmSharedFunction(
    WasmSimilarFunctions Copied, int ParameterCount, IReadOnlyList<WasmPlaceValue> Values, IReadOnlyList<int> Constants,
    IReadOnlyList<int> Callees)
{
    // The slot, if the copies hand one over, and the constants.
    public int AddedParameterCount => (Callees.Count > 0 ? 1 : 0) + Constants.Count;
}
