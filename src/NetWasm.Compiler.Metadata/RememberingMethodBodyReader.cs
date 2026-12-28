// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

// The bodies read last, each in a place its method's name picks, until another method takes the place: rules that look into
// what a method calls ask for the same few bodies again and again, and no more than the places hold is kept alive. Threads
// that race for a place read a body twice, which is only slower. A body does not change once read, and a method that cannot
// be read fails each time.
internal sealed class RememberingMethodBodyReader(IMethodBodyReader bodies) : IMethodBodyReader
{
    internal const int Places = 1024;

    private readonly IMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly Known?[] _places = new Known?[Places];

    public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => _bodies.ReadMethodBody(method);

    public CilMethodBody ReadMethodBody(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        ref var place = ref _places[(uint)method.CanonicalName.GetHashCode(StringComparison.Ordinal) % Places];
        if (Volatile.Read(ref place) is { } known && ReferenceEquals(known.Method.Definition, method.Definition) &&
            known.Method.CanonicalName == method.CanonicalName)
        {
            return known.Body;
        }

        var body = _bodies.ReadMethodBody(method);
        Volatile.Write(ref place, new(method, body));
        return body;
    }

    private sealed record Known(MethodInstanceModel Method, CilMethodBody Body);
}
