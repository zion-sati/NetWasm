// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

// Finds the methods of an assembly that name a state machine of their own type, by method.
internal interface IStateMachineKickoffFinder
{
    Dictionary<MethodDefinitionHandle, AsyncStateMachineKickoff> Find(MetadataReader reader);
}
