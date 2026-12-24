// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class IntrinsicRequirementReader(
    IEnumIntrinsicReader enums,
    IAllocatedStringReader strings,
    IIntrinsicHelperResolver helpers) : IIntrinsicRequirementReader
{
    private readonly IEnumIntrinsicReader _enums =
        enums ?? throw new ArgumentNullException(nameof(enums));
    private readonly IAllocatedStringReader _strings =
        strings ?? throw new ArgumentNullException(nameof(strings));
    private readonly IIntrinsicHelperResolver _helpers =
        helpers ?? throw new ArgumentNullException(nameof(helpers));

    public ImmutableArray<EnumMetadataRequirement> Read(
        MethodInstanceModel method, RuntimeIntrinsic intrinsic, ReachabilityRequirements into)
    {
        var enumRequirements = _enums.Read(method, intrinsic, into);
        // Every string comes from FastAllocateString, so it is what allocates them.
        if (intrinsic == RuntimeIntrinsic.StringAllocate)
        {
            _strings.Read(into);
        }
        if (intrinsic is RuntimeIntrinsic.EnumCompareTo or
            RuntimeIntrinsic.EnumToObject)
        {
            into.Exceptions.Add(new(ManagedExceptionKind.Argument, "System.ArgumentException"));
        }
        if (intrinsic == RuntimeIntrinsic.EnumToObject)
        {
            into.Exceptions.Add(new(
                ManagedExceptionKind.ArgumentNull,
                "System.ArgumentNullException"));
        }
        if (intrinsic == RuntimeIntrinsic.EnumGetValues && method.MethodArguments.IsEmpty)
        {
            into.Exceptions.Add(new(ManagedExceptionKind.NotSupported, "System.NotSupportedException"));
        }
        if (intrinsic == RuntimeIntrinsic.EnumConvert)
        {
            into.Exceptions.Add(new(
                ManagedExceptionKind.ArgumentNull,
                "System.ArgumentNullException"));
            into.Exceptions.Add(new(
                ManagedExceptionKind.InvalidCast,
                "System.InvalidCastException"));
        }
        if (_helpers.Resolve(intrinsic) is { } helper) into.EnqueuedMethods.Add(helper);
        return enumRequirements;
    }
}
