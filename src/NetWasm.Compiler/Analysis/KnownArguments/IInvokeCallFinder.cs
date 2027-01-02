// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A call of a delegate's Invoke: the call's index and the Invoke it names.
internal sealed record InvokeCall(int Call, MethodInstanceModel Method);

internal interface IInvokeCallFinder
{
    // The calls of a delegate's Invoke in the body, in order.
    ImmutableArray<InvokeCall> Find(CilMethodBody body);
}
