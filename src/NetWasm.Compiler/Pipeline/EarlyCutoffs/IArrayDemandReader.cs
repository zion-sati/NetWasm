// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Reads which of the intrinsics that make arrays the last full compile's program calls.</summary>
internal interface IArrayDemandReader
{
    RuntimeIntrinsicDemands Read(EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
