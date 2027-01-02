// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IFieldAddressUseReader
{
    // The instruction that takes the address of a field of the given type that the instruction at the given index pushed,
    // where nothing keeps the address past it; null where something may.
    int? Read(ObjectReplacementMethod method, int address, CliTypeIdentity type);
}
