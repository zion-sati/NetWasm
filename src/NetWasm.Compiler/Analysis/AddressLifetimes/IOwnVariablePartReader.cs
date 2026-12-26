// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface IOwnVariablePartReader
{
    // The type of the part of one of the method's own variables that an address the block's instruction takes was made the
    // address of; null when it may be an address of anything else. slot: the address's place on the stack before the
    // instruction, counted from the bottom.
    CliTypeIdentity? Read(AddressedCode code, int index, int slot);
}
