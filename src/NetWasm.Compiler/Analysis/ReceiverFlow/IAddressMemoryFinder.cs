// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The memories each address a body recorded may point into.
internal interface IAddressMemoryFinder
{
    AddressMemories Find(AddressUses uses);
}
