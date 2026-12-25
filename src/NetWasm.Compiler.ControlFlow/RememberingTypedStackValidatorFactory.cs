// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

// One validator for all who ask for the same program, so that a rule finds the stacks the rule before it did. A program's
// stacks are its own: another program's validator takes the last one's place.
internal sealed class RememberingTypedStackValidatorFactory(ITypedStackValidatorFactory stacks) : ITypedStackValidatorFactory
{
    private readonly ITypedStackValidatorFactory _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly object _lastLock = new();
    private ITypeRepository? _types;
    private IFieldRepository? _fields;
    private IMethodRepository? _methods;
    private RememberingTypedStackValidator? _last;

    public ITypedStackValidator Create(ITypeRepository types, IFieldRepository fields, IMethodRepository methods)
    {
        lock (_lastLock)
        {
            if (_last is null || !ReferenceEquals(_types, types) || !ReferenceEquals(_fields, fields) || !ReferenceEquals(_methods, methods))
            {
                _last = new(_stacks.Create(types, fields, methods), new RecentResults<ControlFlowGraph, ValidatedControlFlowGraph>());
                (_types, _fields, _methods) = (types, fields, methods);
            }
            return _last;
        }
    }
}
