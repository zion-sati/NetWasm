// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal interface IGenericRecursionBodyWriter
{
    // The body that replaces a cut instance.
    CilMethodBody Write(MethodInstanceModel method);
}
