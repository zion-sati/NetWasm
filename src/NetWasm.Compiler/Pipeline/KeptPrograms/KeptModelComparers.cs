// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Which models a program's writer takes for the same, and so writes once.</summary>
internal sealed record KeptModelComparers(
    IEqualityComparer<MethodInstanceModel> Methods,
    IEqualityComparer<FieldInstanceModel> Fields,
    IEqualityComparer<DispatchTargetModel[]> Targets)
{
    // One object is one model: the quickest, for a program that is kept.
    public static KeptModelComparers ByReference { get; } = new(ReferenceEqualityComparer.Instance, ReferenceEqualityComparer.Instance, ReferenceEqualityComparer.Instance);

    // Two programs that say the same are written alike, whichever objects they share.
    public static KeptModelComparers ByName { get; } = ByNameOf(new());

    private static KeptModelComparers ByNameOf(KeptModelNameComparer names) => new(names, names, names);
}
