// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IArgumentKindReader
{
    // The stack kind of the argument an ldarg or starg names, from the method instance's signature, or the
    // definition's for a body without one. Null for an instance method's receiver or an index past the parameters.
    CliValueKind? Read(CilMethodBody body, int index);
}
