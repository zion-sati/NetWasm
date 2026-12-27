// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.MethodLookups;

public interface INamedMethodLookupFinder
{
    // The first assembly with a method that may look one of the names up (Type.GetMethod); null where none does. The compiler
    // answers a lookup by the methods there are where the calling method itself names one, in a build that inlines nothing.
    AssemblyIdentity? Find(IReadOnlyCollection<ManagedAssembly> assemblies, IReadOnlySet<string> names);
}
