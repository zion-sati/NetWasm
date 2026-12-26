// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// The constant takes the place of the call (HardwareIntrinsicSupportCallRewriter).
internal sealed class AcceleratedVectorFactReader(IAcceleratedVectorAnswerReader vectors) : ICalleeFactReader
{
    private readonly IAcceleratedVectorAnswerReader _vectors = vectors ?? throw new ArgumentNullException(nameof(vectors));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _vectors.Read(method)?.ToString(CultureInfo.InvariantCulture);
    }
}
