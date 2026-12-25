// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IRunningNumbersReader
{
    // The numbers the last compile's program knows its parts by, with those the edits served from it since gave out.
    ProgramNumbers Read(KeptCompilation kept, MetadataCompilationSnapshot metadata, ITypeIdentityResolver types);
}
