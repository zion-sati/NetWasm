// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

// Finds the MoveNextAsync and DisposeAsync of an assembly's async iterator machines, by method.
internal interface IAsyncIteratorMemberFinder
{
    Dictionary<MethodDefinitionHandle, AsyncIteratorMember> Find(MetadataReader reader);
}
