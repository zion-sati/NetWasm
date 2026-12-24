// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface IAddressOriginReader
{
    // Where the value the instruction pushes comes from, given the origins of the stack it starts with.
    AddressOrigin Read(CilInstruction instruction, IReadOnlyList<AddressOrigin> origins, ByRefMethodFacts facts);
}
