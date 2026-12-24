// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.TypeNames;

// The names of a type a program reads: Type.Name, Type.FullName and Type.ToString().
internal enum TypeNameKind
{
    Name,
    FullName,
    DisplayName,
}
