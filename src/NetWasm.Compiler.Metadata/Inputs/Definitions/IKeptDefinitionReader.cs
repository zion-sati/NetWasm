// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IKeptDefinitionReader
{
    // The assembly's definitions as this compile knows them, and those of the last compile it no longer has, whose tokens
    // stay taken as long as a running program is patched.
    FrozenDictionary<DefinitionIdentity, KeptDefinition> Read(ManagedAssembly assembly, AssemblyInputDetail? last);
}
