// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class ExportConversionReader(IBoundaryConversionCollector conversions) : IExportConversionReader
{
    private readonly IBoundaryConversionCollector _conversions =
        conversions ?? throw new ArgumentNullException(nameof(conversions));

    public ImmutableDictionary<string, MethodInstanceModel> Read(
        MethodDefinitionModel method, JavaScriptAsyncMethodBinding? asyncBinding, ReachabilityRequirements into) =>
        _conversions.Collect(Values(method, asyncBinding), into.EnqueuedMethods);

    // An export's arguments enter managed code and its result, or settled value, leaves it.
    private static IEnumerable<BoundaryValue> Values(
        MethodDefinitionModel method, JavaScriptAsyncMethodBinding? asyncBinding)
    {
        foreach (var parameter in method.Signature.ParameterSignatureTypes) yield return new(parameter, true);
        yield return new(asyncBinding?.Return.ResultType ?? method.Signature.ReturnSignatureType, false);
    }
}
