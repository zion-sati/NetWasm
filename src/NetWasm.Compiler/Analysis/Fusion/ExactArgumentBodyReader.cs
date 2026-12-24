// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Fusion;

// The specialized body is the one the inliner puts in the caller. What the caller's rounds then fold with the object they
// see made there, its type tests and its null tests, folds here with a parameter declared as the exact type and never null:
// of an operator's arms for the sources it knows, the object's own is left. A receiver keeps its class, which its methods
// seldom test.
internal sealed class ExactArgumentBodyReader(
    ICalleeMethodBodyReader bodies,
    IMethodSpecializer specializer,
    IMethodSpecializer arranger) : IExactArgumentBodyReader
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IMethodSpecializer _specializer = specializer ?? throw new ArgumentNullException(nameof(specializer));
    private readonly IMethodSpecializer _arranger = arranger ?? throw new ArgumentNullException(nameof(arranger));

    public CilMethodBody? Read(MethodInstanceModel method, int argument, CliTypeIdentity exactType)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(exactType);
        if (!method.Definition.HasManagedBody || !_bodies.TryReadMethodBody(method, out var body)) return null;
        var known = body with
        {
            MethodInstance = Declared(method, argument - method.FirstParameterArgument, exactType),
            NonNullArguments = body.NonNullArguments.Add(argument),
        };
        return _arranger.Rewrite(_specializer.Rewrite(known)) with { MethodInstance = method };
    }

    private static MethodInstanceModel Declared(MethodInstanceModel method, int parameter, CliTypeIdentity type) =>
        parameter < 0 ? method : method with
        {
            Signature = method.Signature with
            {
                ParameterSignatureTypes = method.Signature.ParameterSignatureTypes.SetItem(parameter, type),
            },
        };
}
