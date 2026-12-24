// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

internal sealed class AssemblyStructSourceFactory : IAssemblyStructSourceFactory
{
    public IAssemblyStructSource Create(AssemblyDefinitions definitions) => new AssemblyStructSource(definitions);
}
