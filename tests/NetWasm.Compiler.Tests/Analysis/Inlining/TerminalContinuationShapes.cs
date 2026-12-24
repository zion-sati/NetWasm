// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

// A caller that calls a void static callee and returns its argument, the callee, and the planner composed of its
// real actors.
internal static class TerminalContinuationShapes
{
    private static readonly AssemblyIdentity Assembly = new("TerminalContinuationTests");
    public static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "", "Owner", false);

    public static TerminalContinuationInliningPlanner Planner() =>
        new(new TerminalCallSiteChecker(), new TerminalSuffixReader(), new SuffixBranchChecker());

    public static (TerminalContinuationInliningRequest Request, ImmutableArray<CilInstruction> Suffix) Request()
    {
        var caller = Method("Caller", MethodSignatureModel.Create(Int32, Int32), 1);
        var callee = Method("Callee", MethodSignatureModel.Create(Void, Int32), 2);
        var call = new CilInstruction(1, 2, CilOperation.Call, new CilOperand.MethodInstance(callee));
        var body = Body(
            caller.Definition,
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                call,
                new(2, 3, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ]);
        var calleeBody = Body(callee.Definition, [new(0, 1, CilOperation.Return, new CilOperand.None())]);
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [call.Offset] = [CliValueKind.I4],
            [3] = [CliValueKind.I4],
        };
        return (
            new(
                body,
                1,
                new ManagedInliningPlan(callee, calleeBody)
                {
                    ILBytes = calleeBody.Instructions[^1].NextOffset,
                    InstructionEntryStacks =
                        ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty
                            .Add(0, ImmutableArray<CliValueKind>.Empty),
                },
                stacks),
            body.Instructions[2..]);
    }

    public static MethodInstanceModel Method(
        string name,
        MethodSignatureModel signature,
        int token,
        bool isStatic = true)
    {
        var definition = new MethodDefinitionModel(
            new(Assembly, 0x06000000 + token),
            new(Assembly, 0x02000001),
            name,
            isStatic,
            signature,
            1);
        return new(definition, Owner, [], signature);
    }

    public static CilMethodBody Body(MethodDefinitionModel method, ImmutableArray<CilInstruction> instructions) =>
        new(method, 2, [], instructions)
        {
            LocalSignatureTypes = [],
        };
}
