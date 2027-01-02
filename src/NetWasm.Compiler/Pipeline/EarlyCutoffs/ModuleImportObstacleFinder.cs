// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The build supplies each module JSHost.ImportAsync names, which a full compile finds through the calls of the whole program.
/// An edited method with one of those calls may name another. A running page has the modules it started with, whatever is found.
/// </summary>
internal sealed class ModuleImportObstacleFinder : IModuleImportObstacleFinder
{
    public string? Find(EditedMethods analyzed, ImmutableArray<string> namingMethods)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        if (namingMethods.IsEmpty) return null;
        return analyzed.Methods.FirstOrDefault(method => method.Instructions.CallSites.Any(call => namingMethods.Contains(call.Target.CanonicalName, StringComparer.Ordinal)))
            is { } method ? $"{method.Method.CanonicalName} may name a module to JSHost.ImportAsync, which only a full compile finds" : null;
    }
}
