// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Layout;

internal interface ITypeIdNumberer
{
    // Each type's number, by the id it was found with. Every type id of a program comes from here.
    IReadOnlyDictionary<int, TypeNumber> Number(IReadOnlyCollection<NumberedType> types);
}
