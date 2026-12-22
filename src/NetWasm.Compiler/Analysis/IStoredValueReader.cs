// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IStoredValueReader
{
    // Adds the values the instruction stores, passes or returns, each with the type declared for it: a local's or
    // argument's, a parameter's or the method's return type. A list the caller reuses, since this runs for every
    // instruction of every method.
    void Read(CilMethodBody body, CilInstruction instruction, List<StoredValue> stored);
}
