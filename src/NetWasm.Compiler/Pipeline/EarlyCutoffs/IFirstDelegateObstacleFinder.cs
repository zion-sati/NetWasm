// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Finds an edited method that brings delegates to a program which has none.</summary>
internal interface IFirstDelegateObstacleFinder
{
    string? Find(EditedMethods analyzed, IRuntimeObjectLayout objects, ProgramMetadataServices metadata);
}
