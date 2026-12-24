// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface ITypePropertyCallReader
{
    // The name of the System.Type property an instance getter call reads, when it is one of the five this rule
    // answers (a getter returning an int and taking nothing); none for any other call.
    string? Read(CilInstruction call);
}
