// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Initialization;

internal sealed class LocalZeroingWriter : ILocalZeroingWriter
{
    public IEnumerable<(CilOperation Operation, CilOperand Operand)> Zero(
        CilMethodBody body, IEnumerable<int> locals, int calleeLocalStart)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(locals);
        foreach (var local in locals)
        {
            var slot = new CilOperand.Index(calleeLocalStart + local);
            var store = (CilOperation.StoreLocal, (CilOperand)slot);
            switch (body.Locals[local])
            {
                case CliValueKind.ValueType or CliValueKind.V128:
                    yield return (CilOperation.LoadLocalAddress, slot);
                    yield return (CilOperation.InitializeObject, new CilOperand.TypeIdentity(body.LocalSignatureTypes[local]));
                    break;
                case CliValueKind.I4:
                    yield return (CilOperation.LoadInt32, new CilOperand.ConstantI4(0));
                    yield return store;
                    break;
                case CliValueKind.I8:
                    yield return (CilOperation.LoadInt64, new CilOperand.ConstantI8(0));
                    yield return store;
                    break;
                case CliValueKind.F4:
                    yield return (CilOperation.LoadFloat32, new CilOperand.ConstantF4(0));
                    yield return store;
                    break;
                case CliValueKind.F8:
                    yield return (CilOperation.LoadFloat64, new CilOperand.ConstantF8(0));
                    yield return store;
                    break;
                case CliValueKind.NativeInt:
                    yield return (CilOperation.LoadInt32, new CilOperand.ConstantI4(0));
                    yield return (CilOperation.ConvertNativeInt, new CilOperand.None());
                    yield return store;
                    break;
                case CliValueKind.ManagedReference:
                    yield return (CilOperation.LoadNull, new CilOperand.None());
                    yield return store;
                    break;
            }
        }
    }
}
