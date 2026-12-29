// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A method that makes a collection and reads it as an IEnumerable<T> gets its enumerator through the interface, so the
// enumerator shows only once the call is the class's own. The rules for what a method knows of the values it holds are asked
// only where it both makes an object and calls one virtually for another.
internal sealed class MadeObjectCallRewriter(ICalledMethodResolver calledMethods, IMethodSpecializer heldValues) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IMethodSpecializer _heldValues = heldValues ?? throw new ArgumentNullException(nameof(heldValues));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Instructions.Any(static instruction => instruction.Operation == CilOperation.NewObject) && body.Instructions.Any(GivesAnObject)
            ? _heldValues.Rewrite(body)
            : body;
    }

    private bool GivesAnObject(CilInstruction instruction) =>
        instruction.Operation == CilOperation.CallVirtual &&
        _calledMethods.Resolve(instruction) is { Definition.IsVirtual: true, Signature.ReturnType: CliValueKind.ManagedReference };
}
