// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IInstanceMethodReferenceReader
{
    // Each instruction that names an instance method of a reference type other than by newobj, by index, and the
    // method it names.
    IEnumerable<(int Index, MethodInstanceModel Target)> Read(CilMethodBody body);
}
