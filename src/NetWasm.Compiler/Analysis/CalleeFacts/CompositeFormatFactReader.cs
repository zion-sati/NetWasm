// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// The typed form of string.Format a call becomes (ConstantCompositeFormatRewriter).
internal sealed class CompositeFormatFactReader(ICompositeFormatCallResolver formats) : ICalleeFactReader
{
    private readonly ICompositeFormatCallResolver _formats = formats ?? throw new ArgumentNullException(nameof(formats));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _formats.Resolve(new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(method)))?.ToString();
    }
}
