// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal sealed class GenericRecursionBodyWriter(
    IMethodDisplayNamer namer,
    IRecursionExceptionResolver exceptions,
    int limit,
    int breadth) : IGenericRecursionBodyWriter
{
    private readonly IMethodDisplayNamer _namer =
        namer ?? throw new ArgumentNullException(nameof(namer));
    private readonly IRecursionExceptionResolver _exceptions =
        exceptions ?? throw new ArgumentNullException(nameof(exceptions));
    private readonly int _limit = limit;
    private readonly int _breadth = breadth;
    private MethodInstanceModel? _exceptionConstructor;

    public CilMethodBody Write(MethodInstanceModel method)
    {
        var constructor = _exceptionConstructor ??= _exceptions.Resolve();
        var name = _namer.Name(method);
        var message = $"Generic expansion to '{name}' was aborted due to generic recursion: its " +
            $"instantiation grows through its own code past {_limit} levels or {_breadth} instances of its method.";
        return new CilMethodBody(method.Definition, 1, [],
        [
            new(0, 1, CilOperation.LoadString, new CilOperand.UserString(message)),
            new(1, 2, CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
            new(2, 3, CilOperation.Throw, new CilOperand.None()),
        ])
        {
            MethodInstance = method,
            GenericRecursion = new(name, message),
        };
    }
}
