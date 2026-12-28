// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>What the build's output calls the methods an edit changed.</summary>
internal interface IEditedMethodDescriber
{
    string Describe(IReadOnlyCollection<EntityKey> edited, ProgramMetadataServices metadata);
}
