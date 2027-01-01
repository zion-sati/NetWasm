// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

internal interface IInvokedDelegateReader
{
    /// <summary>The Invoke methods of the delegate types whose delegates the code calls, or makes other delegates of, once for each type.</summary>
    IEnumerable<MethodInstanceModel> Read(IEnumerable<CilInstruction> instructions);
}
