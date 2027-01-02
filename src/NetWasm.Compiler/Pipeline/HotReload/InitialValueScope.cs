// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

// Class is the constructor's, New are the fields nothing stored into before the constructor ran, and App the names of the assemblies the app's own code is in.
internal sealed record InitialValueScope(EntityKey Class, IReadOnlySet<EntityKey> New, IReadOnlySet<string> App, ProgramMetadataServices Metadata);
