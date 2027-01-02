// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Barebones.Records;

// A record class asks for typeof of itself, to compare its type with another record's. The program has no Type objects, so the
// record's property calls the library's RecordType<T>, whose answer is only good for that comparison.
internal sealed class RecordTypeRewriter(ITypeFinder types, IMethodRepository methods, IMethodInstanceResolver methodInstances) : IMethodRewriteRule
{
    private const string TypeName = "NetWasm.RecordType`1";
    private const string MethodName = "Get";

    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body is not
            {
                Method.Name: "get_EqualityContract",
                Instructions: [{ Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity { Value: var record } } token,
                { Operation: CilOperation.Call } call, { Operation: CilOperation.Return } end],
            } || record.ContainsGenericParameters)
        {
            return body;
        }
        var get = _types.FindType(TypeName, "a record class").Methods.Select(_methods.GetMethod)
            .ContractMember(static method => method.Name == MethodName, TypeName, MethodName, "for a record class");
        return body with
        {
            Instructions =
            [
                token with { Operation = CilOperation.Nop, Operand = new CilOperand.None() },
                call with
                {
                    Operand = new CilOperand.MethodInstance(_methodInstances.ResolveMethodInstance(
                        get.Key.Assembly, get.Key.MetadataToken, MethodName, 0, new([record], []))),
                },
                end,
            ],
        };
    }
}
