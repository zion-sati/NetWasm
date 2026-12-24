// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// A value type's receiver is its address.
internal sealed class ArgumentTypeReader : IArgumentTypeReader
{
    public CliTypeIdentity Read(ManagedMethodBody method, int index)
    {
        if (!method.Method.Definition.IsStatic && index == 0)
        {
            return method.Method.DeclaringType.IsValueType
                ? CliTypeIdentity.ManagedByReference(method.Method.DeclaringType)
                : method.Method.DeclaringType;
        }
        return method.Method.Signature.ParameterSignatureTypes[
            index - method.Method.FirstParameterArgument];
    }
}
