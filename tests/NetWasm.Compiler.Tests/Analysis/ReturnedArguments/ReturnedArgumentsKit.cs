// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

// A caller of methods that take references, in straight-line code, with the stack each instruction starts with.
internal static class ReturnedArgumentsKit
{
    internal static readonly AssemblyIdentity Assembly = new("fixture");
    internal static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    internal static readonly CliTypeIdentity Number = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    internal static readonly CliTypeIdentity Wide = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    internal static readonly CliTypeIdentity Text = CliTypeIdentity.Named(Assembly, "Fixture", "Text", isValueType: false);
    internal static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixture", "Pair", isValueType: true);
    internal static readonly CliTypeIdentity Large = CliTypeIdentity.Named(Assembly, "Fixture", "Large", isValueType: true);
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);

    internal static CliTypeIdentity Ref(CliTypeIdentity type) => CliTypeIdentity.ManagedByReference(type);

    internal static MethodInstanceModel Method(int token, CliTypeIdentity result, params CliTypeIdentity[] parameters) =>
        Method(token, isStatic: true, result, parameters);

    internal static MethodInstanceModel Method(int token, bool isStatic, CliTypeIdentity result, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(result, [.. parameters]);
        return new(new(new(Assembly, 0x06000000 + token), Owner, "M" + token, isStatic, signature, 1), Text, [], signature);
    }

    internal static CilOperand.MethodInstance Calling(MethodInstanceModel method) => new(method);

    // The code as a method of the parameters, with the locals.
    internal static CilMethodBody Body(CliTypeIdentity[] parameters, CliTypeIdentity[] locals, CilBuilder code, params CilExceptionRegion[] regions)
    {
        var method = Method(0x100, Void, parameters);
        return new(method.Definition, 8, [.. locals.Select(static local => local.StackKind)], code.Build())
        {
            LocalSignatureTypes = [.. locals],
            ExceptionRegions = [.. regions],
            MethodInstance = method,
        };
    }

    internal static AddressedBody Addressed(CilMethodBody body)
    {
        var validated = new StraightStacks().Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
        return new(body, validated, new StackValueOriginAnalysis().Analyze(validated));
    }

    internal static string[] Lines(CilMethodBody body) => [.. Lines(body.Instructions.Select(static line => (line.Operation, line.Operand)))];

    internal static IEnumerable<string> Lines(IEnumerable<(CilOperation Operation, CilOperand Operand)> code) => code.Select(static line => line.Operand switch
    {
        CilOperand.Index index => $"{line.Operation} {index.Value}",
        CilOperand.MethodInstance method => $"{line.Operation} {method.Value.Definition.Name}{method.Value.ReturnedArguments}",
        CilOperand.FieldInstance field => $"{line.Operation} {field.Value.Definition.Name}",
        _ => line.Operation.ToString(),
    });

    extension(CilBuilder code)
    {
        internal CilBuilder Address(int local) => code.Local(CilOperation.LoadLocalAddress, local);

        internal CilBuilder ArgumentAddress(int argument) => code.Local(CilOperation.LoadArgumentAddress, argument);

        internal CilBuilder Call(MethodInstanceModel method, CilOperation operation = CilOperation.Call) => code.Op(operation, Calling(method));
    }
}

// The heights of code whose blocks each start with an empty stack.
internal sealed class StraightStacks : ITypedStackValidator
{
    public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
    {
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>();
        foreach (var block in graph.Blocks)
        {
            if (!graph.ReachableBlocks.Contains(block.Index)) continue;
            var height = Entry(block).Length;
            foreach (var instruction in block.Instructions)
            {
                stacks[instruction.Offset] = [.. Enumerable.Repeat(CliValueKind.I4, height)];
                height += Change(instruction);
            }
        }
        return new(graph, graph.Blocks.ToImmutableDictionary(static block => block.Index, Entry), stacks.ToImmutableDictionary());

        // A catch starts with its exception.
        ImmutableArray<CliValueKind> Entry(BasicBlock block) => graph.MethodBody.ExceptionRegions.Any(region =>
            region.Kind == CilExceptionRegionKind.Catch && region.HandlerOffset == block.Instructions[0].Offset) ? [CliValueKind.ManagedReference] : [];
    }

    private static int Change(CilInstruction instruction) => instruction is { Operation: not CilOperation.LoadVirtualFunction, Operand: CilOperand.MethodInstance { Value: var method } }
        ? (method.Signature.ReturnType == CliValueKind.Void ? 0 : 1) - method.ArgumentCount
        : CilStackEffects.Of(instruction) is { } effect ? effect.Pushes - effect.Pops : 0;
}

internal sealed class NamedCalls : ICalledMethodResolver
{
    public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
}

// The arguments given outlive their call.
internal sealed class Lifetimes(params (MethodInstanceModel Callee, int Argument)[] outliving) : IPassedAddressLifetimeReader
{
    internal int Asked { get; private set; }

    public bool Outlives(MethodInstanceModel callee, int argument)
    {
        Asked++;
        return outliving.Contains((callee, argument));
    }
}

internal sealed class CalleeBodies(params CilMethodBody[] bodies) : ICalleeMethodBodyReader
{
    public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) => throw new NotSupportedException();

    public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
        (body = bodies.FirstOrDefault(candidate => candidate.MethodInstance == method)) is not null;
}

// ReturnedValues`2 with its fields and constructor, by the two values' types.
internal sealed class TwoValues : IReturnedValueMembersResolver
{
    internal static readonly CliTypeIdentity Type = CliTypeIdentity.Named(ReturnedArgumentsKit.Assembly, "Fixture", "Values", isValueType: true);
    internal static readonly MethodInstanceModel Constructor = ReturnedArgumentsKit.Method(0x90, isStatic: false, ReturnedArgumentsKit.Void);

    internal ImmutableArray<CliTypeIdentity> Asked { get; private set; } = [];

    public ReturnedValueMembers Resolve(ImmutableArray<CliTypeIdentity> values)
    {
        Asked = values;
        return new(Type, Constructor, [.. values.Select(static (value, index) => new FieldInstanceModel(
            new FieldDefinitionModel(new(ReturnedArgumentsKit.Assembly, 0x04000010 + index), new(ReturnedArgumentsKit.Assembly, 0x02000009), $"Item{index + 1}", value.StackKind, false)
            {
                SignatureType = value,
            }, Type, value))]);
    }
}
