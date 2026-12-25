// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IGeneratedNameOrdinalRewriter
{
    // A compiler-generated name with each ordinal that counts its type's methods given by what the ordinal stands for;
    // any other name as it is.
    string Rewrite(string name, Func<int, string> method);
}
