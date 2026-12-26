// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// The string takes the place of the call (ConstantStringCallRewriter).
internal sealed class ConstantStringFactReader(IConstantStringMethodReader constants) : ICalleeFactReader
{
    private readonly IConstantStringMethodReader _constants = constants ?? throw new ArgumentNullException(nameof(constants));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _constants.Read(method);
    }
}
