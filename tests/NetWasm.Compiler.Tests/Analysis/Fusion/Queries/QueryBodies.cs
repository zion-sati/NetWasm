// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static ObjectReplacementFixtures;

// Bodies whose instructions have the lines given, one after another; the last line goes on to the end.
internal static class QueryBodies
{
    internal static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);

    internal static CilMethodBody Lined(CilBuilder code, params int[] lines)
    {
        var body = Body(code) with { MethodInstance = Root };
        return body with
        {
            Instructions = [.. body.Instructions.Select((instruction, index) => instruction with { SequencePointOffset = lines[Math.Min(index, lines.Length - 1)] })],
        };
    }

    internal static MethodInstanceModel Taking(string name, CliValueKind returned, params CliTypeIdentity[] parameters)
    {
        var method = Method(name.Length, name, isStatic: true, Pair, parameters);
        var signature = MethodSignatureModel.Create(returned == CliValueKind.ManagedReference ? Pair : CliTypeIdentity.FromStackKind(returned), parameters);
        return method with { Signature = signature, Definition = method.Definition with { Signature = signature } };
    }

    internal static CilBuilder Call(this CilBuilder code, MethodInstanceModel method, CilOperation operation = CilOperation.Call) =>
        code.Op(operation, new CilOperand.MethodInstance(method));
}
