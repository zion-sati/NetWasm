// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// The calls C# makes to build a tree, on types whose keys name them, and the analyses of a body made of them.
internal sealed class TreeCodeFixture(HandlerCode code) : IControlFlowGraphBuilder, ITypedStackValidator, IStackSlotOriginAnalyzer, ISymbolFormatter
{
    public static readonly CliTypeIdentity Node = HandlerCode.Type("System.Linq.Expressions", "Expression");
    public static readonly CliTypeIdentity SystemType = HandlerCode.Type("System", "Type");
    public static readonly CliTypeIdentity Field = HandlerCode.Type("System.Reflection", "FieldInfo");
    public static readonly CliTypeIdentity MethodBase = HandlerCode.Type("System.Reflection", "MethodBase");
    private static readonly CliTypeIdentity[] Owners = [Node, SystemType, Field, MethodBase];

    // The code ends where the tree does, which a body can't.
    public ControlFlowGraph Build(CilMethodBody methodBody) => new ControlFlowGraphBuilderFactory().Create().Build(methodBody with
    {
        Instructions = methodBody.Instructions.Add(new(methodBody.Instructions.Length, methodBody.Instructions.Length + 1, CilOperation.Return, new CilOperand.None())),
    });

    public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => new(graph, code.Stacks, code.Stacks);

    public StackSlotOrigins Analyze(ValidatedControlFlowGraph controlFlow) => code.Origins;

    public TreeCode Tree()
    {
        var validated = Validate(Build(code.Body));
        return new(validated, code.Origins, new SoleStoreFinder().Find(validated, code.Origins));
    }

    public string Format(EntityKey key)
    {
        return Owners[key.MetadataToken - 0x02000010].FullName!;
    }

    public string Format(MethodDefinitionModel method) => method.Name;

    public static MethodInstanceModel Method(string name, CliTypeIdentity owner, params CliTypeIdentity[] parameters)
    {
        var method = HandlerCode.Method(name, owner, isStatic: true, parameters: parameters);
        return method with { Definition = method.Definition with { DeclaringType = new(HandlerCode.Assembly, 0x02000010 + Array.IndexOf(Owners, owner)) } };
    }

    // typeof(T)
    public static HandlerCode TypeOf(HandlerCode code, CliTypeIdentity type) =>
        code.Add(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type)).Call(Method("GetTypeFromHandle", SystemType, SystemType), pops: 1, pushes: 1);

    // (MethodInfo)MethodBase.GetMethodFromHandle(method)
    public static HandlerCode MethodToken(HandlerCode code, CliTypeIdentity result)
    {
        var method = HandlerCode.Method("Called", Node);
        method = method with { Signature = new MethodSignatureModel(result, []) };
        return code.Add(CilOperation.LoadMethodToken, new CilOperand.MethodInstance(method))
            .Call(Method("GetMethodFromHandle", MethodBase, MethodBase), pops: 1, pushes: 1)
            .Add(CilOperation.CastClass, pops: 1, pushes: 1);
    }
}
