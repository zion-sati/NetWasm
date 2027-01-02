// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ControlFlow;

internal interface IRecentResults<TSource, TResult>
    where TSource : class
    where TResult : class
{
    // What find makes of the source, or made of it a short while ago.
    TResult Get(TSource source, Func<TSource, TResult> find);
}
