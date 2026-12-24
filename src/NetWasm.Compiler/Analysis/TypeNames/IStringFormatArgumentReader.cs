// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

internal interface IStringFormatArgumentReader
{
    // The type each argument has in a call of StringCompositeFormat.Format, or null for any other instruction.
    ImmutableArray<CliTypeIdentity>? Read(CilInstruction instruction);
}
