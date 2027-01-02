// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Barebones;

// `x.GetType() == typeof(T)` and `!=` need no Type objects: the library's NetWasm.ExactType compares the numbers of the two types,
// which an object starts with and which a type's handle is. `x?.GetType()` brings a null to the comparison where x is null, and a null is
// of no type. Any other GetType() is a construct the program cannot have.
internal sealed class ExactTypeTestRewriter(
    ITypeFinder types, IMethodRepository methods, ILibraryCallReader calls, IBranchLandingReader landings) : IMethodRewriteRule
{
    private const string TypeName = "NetWasm.ExactType";

    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ILibraryCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IBranchLandingReader _landings = landings ?? throw new ArgumentNullException(nameof(landings));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        BranchLandings? landings = null;
        for (var index = 0; index + 3 < body.Instructions.Length; index++)
        {
            if (body.Instructions[index + 1].Operation != CilOperation.LoadTypeToken || _calls.MethodName(body.Instructions[index]) != "GetType" ||
                _calls.MethodName(body.Instructions[index + 2]) != "GetTypeFromHandle" ||
                Test(_calls.MethodName(body.Instructions[index + 3])) is not { } test)
            {
                continue;
            }
            landings ??= _landings.Read(body.Instructions, Indices(body.Instructions));
            var joined = landings.ByLanding.TryGetValue(index + 1, out var branches);
            if (joined && !branches.All(branch => BringsNull(body.Instructions, landings, branch)) ||
                landings.ByLanding.ContainsKey(index + 2) || landings.ByLanding.ContainsKey(index + 3))
            {
                continue;
            }
            rewritten ??= body.Instructions.ToBuilder();
            rewritten[index] = joined ? Call(body.Instructions[index], "Receiver") : Nop(body.Instructions[index]);
            rewritten[index + 2] = Nop(body.Instructions[index + 2]);
            rewritten[index + 3] = Call(body.Instructions[index + 3], joined ? "Maybe" + test : test);
        }
        return rewritten is null ? body : body with { Instructions = rewritten.ToImmutable() };
    }

    private static Dictionary<int, int> Indices(ImmutableArray<CilInstruction> instructions)
    {
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        return indices;
    }

    // What another branch brings may be a Type object, which the library would read as the object itself.
    private static bool BringsNull(ImmutableArray<CilInstruction> instructions, BranchLandings landings, int branch) =>
        branch > 0 && instructions[branch].Operation == CilOperation.Branch && instructions[branch - 1].Operation == CilOperation.LoadNull &&
        !landings.ByLanding.ContainsKey(branch);

    private static CilInstruction Nop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };

    private CilInstruction Call(CilInstruction instruction, string name) =>
        instruction with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(Find(name)) };

    private static string? Test(string? comparison) => comparison switch
    {
        "op_Equality" => "Is",
        "op_Inequality" => "IsNot",
        _ => null,
    };

    private MethodInstanceModel Find(string name)
    {
        var type = _types.FindType(TypeName, "a comparison with GetType()");
        var method = type.Methods.Select(_methods.GetMethod)
            .ContractMember(candidate => candidate.Name == name, TypeName, name, "for a comparison with GetType()");
        return new(method, CliTypeIdentity.FromDefinition(type), [], method.Signature);
    }
}
