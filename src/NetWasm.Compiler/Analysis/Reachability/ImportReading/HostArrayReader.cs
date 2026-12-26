// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class HostArrayReader(ITypeFinder typeFinder) : IHostArrayReader
{
    private readonly ITypeFinder _typeFinder = typeFinder ?? throw new ArgumentNullException(nameof(typeFinder));

    public void Read(CliTypeIdentity returnType, ReachabilityRequirements into)
    {
        if (!JavaScriptValueArray.IsSupported(returnType))
        {
            return;
        }
        into.AllocatedTypes.Add(returnType);
        into.ConstructedTypes.Add(returnType);
        into.Types.Add(_typeFinder.FindType("System.Array", "an array that an import returns").Key);
        into.Types.Add(_typeFinder.FindType(JavaScriptValueArray.GetElementTypeName(returnType), "an array that an import returns").Key);
        into.Exceptions.Add(new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"));
    }
}
