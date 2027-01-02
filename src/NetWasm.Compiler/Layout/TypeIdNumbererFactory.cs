// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Layout;

internal sealed class TypeIdNumbererFactory : ITypeIdNumbererFactory
{
    public ITypeIdNumberer Create(ProgramNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(numbers);
        return numbers.Types.IsEmpty ? new PreorderTypeIdNumberer() : new AppendingTypeIdNumberer(numbers.Types);
    }
}
