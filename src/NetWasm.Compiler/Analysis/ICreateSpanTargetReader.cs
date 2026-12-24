// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface ICreateSpanTargetReader
{
    // The span type and the element type of a call of RuntimeHelpers.CreateSpan<T>(RuntimeFieldHandle) that CoreLib
    // declares, public and static, returning ReadOnlySpan<T> of a closed T; none for any other method.
    CreateSpanTarget? Read(MethodInstanceModel? target);
}

internal sealed record CreateSpanTarget(CliTypeIdentity SpanType, CliTypeIdentity ElementType);
