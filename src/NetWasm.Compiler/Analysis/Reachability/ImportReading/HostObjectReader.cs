// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class HostObjectReader(ITypeDefinitionResolver typeDefinitions) : IHostObjectReader
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public void Read(CliTypeIdentity returnType, ReachabilityRequirements into)
    {
        if (!IsHostObject(returnType))
        {
            return;
        }
        into.Types.Add(_typeDefinitions.ResolveTypeIdentity(returnType).Key);
        // The import adapter allocates these wrappers without a CIL newobj.
        // Register the runtime producer too, so interface dispatch can discover
        // their implementations. Parameter-only references allocate nothing.
        into.AllocatedTypes.Add(returnType);
        into.Exceptions.Add(new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"));
    }

    private static bool IsHostObject(CliTypeIdentity type) =>
        type.FullName is
            "System.Runtime.InteropServices.JavaScript.JSObject" or
            "System.Runtime.InteropServices.JavaScript.JSSubscription";
}
