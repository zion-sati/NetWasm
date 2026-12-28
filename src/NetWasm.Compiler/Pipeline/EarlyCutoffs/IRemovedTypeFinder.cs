// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IRemovedTypeFinder
{
    // The first definition the type is made of that its assembly no longer has.
    CliTypeIdentity? Find(CliTypeIdentity type);
}
