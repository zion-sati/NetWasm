// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests;

// A method that calls Compare on its argument at offset 1, and the methods that the call may run.
internal static class DispatchedCalls
{
    private static readonly AssemblyIdentity Assembly = new("Dispatched");
    private static readonly MethodSignatureModel Signature = MethodSignatureModel.Create(CliValueKind.Void);

    public static DispatchTargetModel Target(int number, bool constructed = false)
    {
        var type = CliTypeIdentity.Named(Assembly, "Tests", $"Target{number}", false);
        if (constructed) type = CliTypeIdentity.GenericInstantiation(type, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);
        return new(type, new(new(new(Assembly, 0x06000010 + number), new(Assembly, 0x02000010 + number), "Compare", false, Signature, 1),
            type, [], Signature));
    }

    // The call as a decision about it, with the methods that collect. In a protected block its handler sees what it throws.
    public static RootDecisionRequest Request(MethodInstanceModel[] collecting, bool isProtected = false, CilOperation operation = CilOperation.CallVirtual)
    {
        var body = Body(isProtected, operation);
        return new(body, 0, body.Body.Instructions[1],
            Lookups.Of(collecting.Where(static method => !method.IsConstructed).Select(static method => method.Definition.Key).ToHashSet()),
            Lookups.Of(collecting.Where(static method => method.IsConstructed).Select(static method => method.CanonicalName).ToHashSet()));
    }

    public static string CallSite(ManagedMethodBody body) => $"{body.Method.CanonicalName}@00000001";

    public static DispatchCallSiteModel Site(ManagedMethodBody body, params DispatchTargetModel[] targets) =>
        new(body.Method.CanonicalName, 1, targets.Length == 0 ? Target(0).Method : targets[0].Method, [.. targets]);

    public static ManagedMethodBody Body(bool isProtected = false, CilOperation operation = CilOperation.CallVirtual)
    {
        var owner = CliTypeIdentity.Named(Assembly, "Tests", "Owner", false);
        var signature = MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 1);
        var instance = new MethodInstanceModel(definition, owner, [], signature);
        (CilOperation Operation, CilOperand Operand)[] code =
        [
            (CilOperation.LoadArgument, new CilOperand.Index(0)), (operation, new CilOperand.MethodInstance(Target(0).Method)),
            (CilOperation.Leave, new CilOperand.BranchTarget(5)), (CilOperation.Pop, new CilOperand.None()),
            (CilOperation.Leave, new CilOperand.BranchTarget(5)), (CilOperation.Return, new CilOperand.None()),
        ];
        var body = new CilMethodBody(definition, 4, [],
            [.. code.Select(static (instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            MethodInstance = instance,
            ExceptionRegions = isProtected ? [new(CilExceptionRegionKind.Catch, 0, 3, 3, 2, new(Assembly, 0x02000001), null)] : [],
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new(instance, new(graph, [], []));
    }
}
