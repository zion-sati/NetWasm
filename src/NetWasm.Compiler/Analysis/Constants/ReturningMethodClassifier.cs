// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// A body without a ret can only be left by throwing (NonReturningCallRewriter).
internal sealed class ReturningMethodClassifier(ICalleeMethodBodyReader methodBodies, IRuntimeIntrinsicRegistry intrinsics) : IReturningMethodClassifier
{
    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ?? throw new ArgumentNullException(nameof(methodBodies));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly ConcurrentDictionary<string, bool> _returns = [];

    public bool Classify(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var definition = method.Definition;
        // An attribute query the lowering may yet replace with its answer (after the rewrite of its calls runs) returns,
        // whatever its fallback body does: dropping the code after it would leave the answer nowhere to go.
        if (Attributes.AttributeQueryApis.IsQuery(method) ||
            !definition.HasBody || definition.UnsafeAccessor is not null ||
            _intrinsics.TryGetIntrinsic(definition.Key, out _) ||
            method.DeclaringType.ContainsGenericParameters ||
            method.MethodArguments.Any(static type => type.ContainsGenericParameters))
        {
            return true;
        }
        // A body that cannot be decoded may return, as far as this can tell.
        return _returns.GetOrAdd(method.CanonicalName, _ => !_methodBodies.TryReadMethodBody(method, out var body) ||
            body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Return));
    }
}
