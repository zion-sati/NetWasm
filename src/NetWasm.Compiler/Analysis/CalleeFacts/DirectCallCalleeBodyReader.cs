// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// Reads a callee's body with the calls on its type parameters made direct, as the instance calls them: `value.TryFormat(…)` on a T
// that is a long is a call of one known method, which a reader can go on into. A body without such calls is as the inner reader's.
internal sealed class DirectCallCalleeBodyReader(ICalleeMethodBodyReader bodies, IMethodSpecializer specializer) : ICalleeMethodBodyReader
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IMethodSpecializer _specializer = specializer ?? throw new ArgumentNullException(nameof(specializer));

    public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
        _bodies.TryReadMethodBody(method, out body);

    public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
    {
        if (!_bodies.TryReadMethodBody(method, out body)) return false;
        if (body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Constrained)) body = _specializer.Rewrite(body);
        return true;
    }
}
