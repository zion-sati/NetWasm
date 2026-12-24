// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline;

/// <summary>A compile the early cutoff may serve: its inputs, metadata and preparation.</summary>
internal sealed record EarlyCutoffRequest(
    CompilerOptions Options,
    MetadataCompilationSnapshot Metadata,
    CompilationPreparation Preparation,
    CompilationInputObservation Inputs);
