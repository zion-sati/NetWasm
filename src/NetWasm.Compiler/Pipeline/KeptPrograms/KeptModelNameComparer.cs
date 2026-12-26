// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Models with the same name are the same, though two analyses made them.</summary>
internal sealed class KeptModelNameComparer : IEqualityComparer<MethodInstanceModel>, IEqualityComparer<FieldInstanceModel>, IEqualityComparer<DispatchTargetModel[]>
{
    public bool Equals(MethodInstanceModel? first, MethodInstanceModel? second) => first?.CanonicalName == second?.CanonicalName;

    public int GetHashCode(MethodInstanceModel method) => StringComparer.Ordinal.GetHashCode(method.CanonicalName);

    public bool Equals(FieldInstanceModel? first, FieldInstanceModel? second) => first?.CanonicalName == second?.CanonicalName;

    public int GetHashCode(FieldInstanceModel field) => StringComparer.Ordinal.GetHashCode(field.CanonicalName);

    public bool Equals(DispatchTargetModel[]? first, DispatchTargetModel[]? second) => Names(first).SequenceEqual(Names(second));

    public int GetHashCode(DispatchTargetModel[] targets) => targets.Length;

    private static IEnumerable<(CliTypeIdentity Receiver, string Method)> Names(DispatchTargetModel[]? targets) =>
        (targets ?? []).Select(static target => (target.ReceiverType, target.Method.CanonicalName));
}
