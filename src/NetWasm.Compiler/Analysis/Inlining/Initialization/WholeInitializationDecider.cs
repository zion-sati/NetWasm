// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Initialization;

// The next path from the address is unconditionally `initobj` on it, or a constructor of the local's type taking it as
// `this` after only plain pushes of its other arguments, none of them reaching the local, as C#'s `default(T)` and
// `new T(...)` into a local are.
internal sealed class WholeInitializationDecider : IWholeInitializationDecider
{
    public bool InitializesWhole(CilMethodBody body, int position, int local)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (position + 1 < instructions.Length && instructions[position + 1].Operation == CilOperation.InitializeObject)
            return true;
        var pushed = 0;
        for (var next = position + 1; next < instructions.Length; next++)
        {
            switch (instructions[next])
            {
                case { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } }:
                    return method.Definition.Name == ".ctor" && !method.Definition.IsStatic &&
                        method.DeclaringType.Equals(body.LocalSignatureTypes[local]) &&
                        method.Signature.ParameterTypes.Length == pushed;
                case { Operation: CilOperation.LoadLocal or CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var other } }
                    when other == local:
                    return false;
                case
                {
                    Operation: CilOperation.LoadArgument or CilOperation.LoadLocal or CilOperation.LoadInt32 or
                    CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull or
                    CilOperation.LoadString or CilOperation.LoadStaticField
                }:
                    pushed++;
                    break;
                default:
                    return false;
            }
        }
        return false;
    }
}
