// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IFirstStaticConstructorReader
{
    // The static constructors an edit gave types the last compile had without one.
    ImmutableArray<MethodDefinitionModel> Read(CompilationInputObservation inputs, ProgramMetadataServices metadata);
}
