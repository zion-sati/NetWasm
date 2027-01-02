// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal sealed class InvokeCallFinder(
    ICalledMethodResolver calledMethods,
    IDelegateMethodClassifier delegateMethods) : IInvokeCallFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IDelegateMethodClassifier _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));

    public ImmutableArray<InvokeCall> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var invokes = ImmutableArray.CreateBuilder<InvokeCall>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (body.Instructions[index].Operation == CilOperation.CallVirtual &&
                _calledMethods.Resolve(body.Instructions[index]) is { } method &&
                _delegateMethods.Classify(method) == DelegateMethodKind.Invoke)
            {
                invokes.Add(new(index, method));
            }
        }
        return invokes.ToImmutable();
    }
}
