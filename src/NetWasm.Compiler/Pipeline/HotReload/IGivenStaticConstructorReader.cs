// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IGivenStaticConstructorReader
{
    // The static constructors that edits gave classes of the running program, with this edit's; last are those before it.
    ImmutableArray<GivenStaticConstructor> Read(CompilationInputObservation inputs, ImmutableArray<GivenStaticConstructor> last, ProgramMetadataServices metadata);
}
