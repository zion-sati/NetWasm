// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A delegate of a virtual method, or a pointer to one, holds the method that the object answers with.
internal sealed class VirtualFunctionCaseFinder : ITypeCaseFinder
{
    public IEnumerable<TypeCase> Find(IReadOnlyList<ManagedMethodBody> methods, IReadOnlyDictionary<string, DispatchCallSiteModel> sites, IRuntimeIntrinsicRegistry intrinsics)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(sites);
        var found = new List<TypeCase>();
        foreach (var method in methods)
        {
            foreach (var instruction in method.Body.Instructions)
            {
                if (instruction.Operation != CilOperation.LoadVirtualFunction) continue;
                found.Add(new(UnitTypeCaseReason.VirtualFunction, sites[$"{method.Method.CanonicalName}@{instruction.Offset:x8}"].Declaration, method.Method));
            }
        }

        return found;
    }
}
