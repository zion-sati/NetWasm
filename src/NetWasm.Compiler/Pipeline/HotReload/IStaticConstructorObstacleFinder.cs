// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IStaticConstructorObstacleFinder
{
    // Why one of the static constructors that edits gave classes cannot run in the running program with the code it has now, or
    // null where each can.
    string? Find(EarlyCutoffRequest request, ImmutableArray<GivenStaticConstructor> given, ProgramMetadataServices metadata);
}
