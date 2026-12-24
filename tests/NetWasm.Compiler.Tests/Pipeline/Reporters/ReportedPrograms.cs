// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Pipeline.Reporters;

// Programs whose methods' bodies carry the marks the pipeline's reporters warn about.
internal static class ReportedPrograms
{
    // The first method is reached by its definition, each other one as a constructed instance.
    public static ReachableProgram Of(params Func<CilMethodBody, CilMethodBody>[] marks)
    {
        var bodies = marks.Select((mark, index) => Body(Method(index), mark)).ToArray();
        return ValidationTestData.Program() with
        {
            Methods = bodies.Take(1).ToImmutableDictionary(body => body.Method.Definition.Key).ToProgramDictionary(),
            ConstructedMethods = bodies.Skip(1).ToImmutableDictionary(body => body.Method.CanonicalName)
                .ToProgramDictionary(),
        };
    }

    public static ReachableProgram Of(params MethodDefinitionModel[] methods) => ValidationTestData.Program() with
    {
        Methods = methods.ToImmutableDictionary(method => method.Key, method => Body(method, body => body))
            .ToProgramDictionary(),
    };

    // Methods of types named here, each calling the ones listed for it.
    public static ReachableProgram Of(params (MethodInstanceModel Method, MethodInstanceModel[] Calls)[] methods)
    {
        var bodies = methods.Select(static method => Body(method.Method.Definition, body => body with
        {
            MethodInstance = method.Method,
            Instructions =
            [
                .. method.Calls.Select(static (callee, index) => new CilInstruction(index, index + 1, CilOperation.LoadFunction, new CilOperand.MethodInstance(callee))),
                .. method.Calls.Select((_, index) => new CilInstruction(method.Calls.Length + index, method.Calls.Length + index + 1, CilOperation.Pop, new CilOperand.None())),
                new CilInstruction(2 * method.Calls.Length, 2 * method.Calls.Length + 1, CilOperation.Return, new CilOperand.None()),
            ],
        }));
        return ValidationTestData.Program() with
        {
            Methods = bodies.ToImmutableDictionary(static body => body.Method.Definition.Key).ToProgramDictionary(),
        };
    }

    public static MethodDefinitionModel Method(int index) => ValidationTestData.Method() with
    {
        Key = new EntityKey(ValidationTestData.Assembly, 0x06000001 + index),
        Name = $"Run{index}",
    };

    private static ManagedMethodBody Body(MethodDefinitionModel method, Func<CilMethodBody, CilMethodBody> mark)
    {
        var instance = new MethodInstanceModel(method, CliTypeIdentity.Named(ValidationTestData.Assembly, "", "Unit", false),
            [], method.Signature);
        var body = mark(new CilMethodBody(method, 0, [], [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())])
        {
            MethodInstance = instance,
        });
        var graph = ((IControlFlowGraphBuilderFactory)new ControlFlowGraphBuilderFactory()).Create().Build(body);
        var empty = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty.Add(0, []);
        return new ManagedMethodBody(body.MethodInstance ?? instance, new ValidatedControlFlowGraph(graph, empty, empty));
    }
}
