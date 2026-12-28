// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class IntrinsicRequirementReader(
    IEnumIntrinsicReader enums,
    IAllocatedStringReader strings,
    IIntrinsicHelperResolver helpers,
    IRuntimeIntrinsicExceptionRequirementProvider exceptions) : IIntrinsicRequirementReader
{
    private readonly IEnumIntrinsicReader _enums =
        enums ?? throw new ArgumentNullException(nameof(enums));
    private readonly IAllocatedStringReader _strings =
        strings ?? throw new ArgumentNullException(nameof(strings));
    private readonly IIntrinsicHelperResolver _helpers =
        helpers ?? throw new ArgumentNullException(nameof(helpers));
    private readonly IRuntimeIntrinsicExceptionRequirementProvider _exceptions =
        exceptions ?? throw new ArgumentNullException(nameof(exceptions));

    public ImmutableArray<EnumMetadataRequirement> Read(
        MethodInstanceModel method, RuntimeIntrinsic intrinsic, ReachabilityRequirements into)
    {
        var enumRequirements = _enums.Read(method, intrinsic, into);
        // Every string comes from FastAllocateString, so it is what allocates them.
        if (intrinsic == RuntimeIntrinsic.StringAllocate)
        {
            _strings.Read(into);
        }
        // A dispatched call names the method it dispatches from, so what this one throws is only known here. Every
        // other intrinsic is named where it is called (ImplicitExceptionDiscovery).
        if (method.Definition.IsVirtual)
        {
            foreach (var requirement in _exceptions.Discover(method.Definition)) into.Exceptions.Add(requirement);
        }
        if (_helpers.Resolve(intrinsic) is { } helper) into.EnqueuedMethods.Add(helper);
        return enumRequirements;
    }
}
