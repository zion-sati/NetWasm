// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class AllocatedStringReader(ITypeFinder typeFinder) : IAllocatedStringReader
{
    private readonly ITypeFinder _typeFinder =
        typeFinder ?? throw new ArgumentNullException(nameof(typeFinder));

    public void Read(ReachabilityRequirements into)
    {
        var stringDefinition = _typeFinder.FindType("System.String", "a string that an import returns");
        into.Types.Add(stringDefinition.Key);
        into.AllocatedTypes.Add(CliTypeIdentity.Named(
            stringDefinition.Key.Assembly,
            stringDefinition.Namespace,
            stringDefinition.Name,
            isValueType: false));
    }
}
