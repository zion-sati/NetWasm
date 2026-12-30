// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Metadata.RemainingTypes;

public interface IOlderAssemblyReader
{
    // An older file of the edited assembly, with the tokens that these inputs know its definitions by.
    ManagedAssembly Read(OlderImage image, ManagedAssembly edited, CompilationInputs inputs);
}
