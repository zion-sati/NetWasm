// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EnumAnswerReader : IEnumAnswerReader
{
    public RuntimeIntrinsic? Read(MethodInstanceModel method, IRuntimeIntrinsicRegistry intrinsics)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(intrinsics);
        return method.DeclaringType.CoreLibFullName == "System.Enum" && intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) ? intrinsic : null;
    }
}
