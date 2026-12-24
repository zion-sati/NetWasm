// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.CallReplacements;

internal sealed class CallReplacementSignatureValidator : ICallReplacementSignatureValidator
{
    public void Validate(CallReplacement replacement, MethodInstanceModel called, bool constructs, MethodInstanceModel target)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        ArgumentNullException.ThrowIfNull(called);
        ArgumentNullException.ThrowIfNull(target);
        if (!constructs && !called.Definition.IsStatic)
            throw Mismatch(replacement, "the replaced call has a receiver; only a static call or a newobj can be replaced");
        // The caller's type parameters would mean nothing to the target.
        if (called.Definition.GenericArity != 0 || called.DeclaringType.Shape is not (CliTypeShape.Named or CliTypeShape.Primitive))
            throw Mismatch(replacement, "the replaced call names a generic method or a member of a constructed type");
        if (!called.Signature.ParameterSignatureTypes.SequenceEqual(target.Signature.ParameterSignatureTypes))
            throw Mismatch(replacement, $"{replacement.Target} does not take the arguments of the replaced call");
        var result = constructs ? called.DeclaringType : called.Signature.ReturnSignatureType;
        if (!target.Signature.ReturnSignatureType.Equals(result))
        {
            throw Mismatch(replacement, $"{replacement.Target} returns '{target.Signature.ReturnSignatureType}', " +
                $"where the replaced call leaves '{result}'");
        }
    }

    private static CompilerException Mismatch(CallReplacement replacement, string problem) =>
        InvalidCallReplacementException.Create(replacement.Caller, replacement.IlOffset, problem);
}
