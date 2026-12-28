// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.MethodLookups;

public interface INamedMemberLookupFinder
{
    // The first assembly with a method that may do the lookup; null where none does. The compiler answers a lookup by the
    // members there are where the calling method itself names one, in a build that inlines nothing.
    AssemblyIdentity? Find(IReadOnlyCollection<ManagedAssembly> assemblies, MemberLookup lookup);
}
