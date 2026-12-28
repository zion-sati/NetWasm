// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IHeldObjectCallReader
{
    // The virtual calls on the object the local holds, by index in the body, with the method each one reaches.
    IReadOnlyDictionary<int, MethodInstanceModel> Read(CilMethodBody body, NullOrObjectLocal local);
}
