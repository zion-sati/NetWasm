// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

internal interface ITypeNameCallReader
{
    // Which of a type's names an instance call on a System.Type returns; none for any other call.
    TypeNameKind? Read(CilInstruction call);
}
