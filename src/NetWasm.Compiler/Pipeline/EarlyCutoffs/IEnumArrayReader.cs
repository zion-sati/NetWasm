// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Reads the array types that Enum.GetValues can make once a program has the types.</summary>
internal interface IEnumArrayReader
{
    IEnumerable<CliTypeIdentity> Read(IEnumerable<CliTypeIdentity> types, EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
