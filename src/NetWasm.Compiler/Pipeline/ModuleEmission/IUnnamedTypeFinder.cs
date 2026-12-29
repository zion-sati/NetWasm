// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IUnnamedTypeFinder
{
    /// <summary>The runtime type IDs of the types whose names the finished program can never read.</summary>
    ImmutableHashSet<int> Find(MetadataCompilationSnapshot metadata, ReachableProgram program, ITypeDescriptorSource descriptors);
}
