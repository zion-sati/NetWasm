// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Reads the array types that Array.CreateInstance can make once code names the types.</summary>
internal interface ICreatedArrayReader
{
    IEnumerable<CliTypeIdentity> Read(IEnumerable<CliTypeIdentity> named, EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
