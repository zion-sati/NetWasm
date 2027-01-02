// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Layout;

internal interface ITypeIdNumbererFactory
{
    // For a program that takes the place of one with these numbers.
    ITypeIdNumberer Create(ProgramNumbers numbers);
}
