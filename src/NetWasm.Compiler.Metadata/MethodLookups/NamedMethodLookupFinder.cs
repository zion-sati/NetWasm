// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.MethodLookups;

internal sealed class NamedMethodLookupFinder(IStringLiteralFinder literals, INamedLookupCallFinder calls) : INamedMethodLookupFinder
{
    private readonly IStringLiteralFinder _literals = literals ?? throw new ArgumentNullException(nameof(literals));
    private readonly INamedLookupCallFinder _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public AssemblyIdentity? Find(IReadOnlyCollection<ManagedAssembly> assemblies, IReadOnlySet<string> names)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        ArgumentNullException.ThrowIfNull(names);
        // A library has few literals and many methods, so its code is read only where it has the name.
        return assemblies.FirstOrDefault(assembly => _literals.Finds(assembly.Reader, names) && _calls.Finds(assembly, names))?.Identity;
    }
}
