// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.FormatCalls;

internal static class FormatMethods
{
    public static readonly AssemblyIdentity Assembly = new("Formats");
    public static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity Objects = CliTypeIdentity.SzArray(Object);
    public static readonly CliTypeIdentity Provider = CliTypeIdentity.Named(Assembly, "System", "IFormatProvider", isValueType: false);
    public static readonly CliTypeIdentity Builder = CliTypeIdentity.Named(Assembly, "System.Text", "StringBuilder", isValueType: false);
    public static readonly CliTypeIdentity Resources = CliTypeIdentity.Named(Assembly, "System", "SR", isValueType: false);

    // A static method returning a string.
    public static MethodInstanceModel Method(string name, CliTypeIdentity owner, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(Text, [.. parameters]);
        return new(new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), name, true, signature, 1), owner, [], signature);
    }

    public static CilMethodBody Body(params (CilOperation Operation, CilOperand? Operand)[] code)
    {
        var instructions = new List<CilInstruction>();
        foreach (var (operation, operand) in code)
        {
            instructions.Add(new(instructions.Count, instructions.Count + 1, operation, operand ?? new CilOperand.None()));
        }
        return new(Method("Forward", Resources).Definition, 8, [], [.. instructions]);
    }

    public static (CilOperation Operation, CilOperand? Operand) Load(int parameter) => (CilOperation.LoadArgument, new CilOperand.Index(parameter));

    public static (CilOperation Operation, CilOperand? Operand) Call(MethodInstanceModel method) =>
        (CilOperation.Call, new CilOperand.MethodInstance(method));

    public static (CilOperation Operation, CilOperand? Operand) Return => (CilOperation.Return, null);
}
