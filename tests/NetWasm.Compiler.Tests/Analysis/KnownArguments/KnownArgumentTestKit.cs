// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

// Bodies written as (operation, operand, stack height on entry) rows, numbered by their position, with the real graph
// builder and stack origin analyzer over a validator that reports the heights written; calls resolve from their operands.
internal static class KnownArgumentTestKit
{
    internal static readonly AssemblyIdentity Assembly = new("KnownFixture");
    internal static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    internal static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(Assembly, "Fixture", "IShape", false);
    internal static readonly CliTypeIdentity Square = CliTypeIdentity.Named(Assembly, "Fixture", "Square", false);
    internal static readonly CliTypeIdentity Circle = CliTypeIdentity.Named(Assembly, "Fixture", "Circle", false);
    internal static readonly CliTypeIdentity Point = CliTypeIdentity.Named(Assembly, "Fixture", "Point", true);
    // The one delegate type, with its constructor and its Invoke of two values.
    internal static readonly CliTypeIdentity Comparison = CliTypeIdentity.Named(Assembly, "Fixture", "Compare", false);
    internal static readonly MethodInstanceModel DelegateConstructor = Method(".ctor", 71, 2, isStatic: false,
        declaringType: Comparison, returns: false);
    internal static readonly MethodInstanceModel Invoke = Method("Invoke", 72, 2, isStatic: false, declaringType: Comparison,
        facts: static definition => definition with { IsVirtual = true, RelativeVirtualAddress = 0 });
    // An enum whose members are 0 to 3, and bool: the parameter types the kit's domain gives constants.
    internal static readonly CliTypeIdentity Mode = CliTypeIdentity.Named(Assembly, "Fixture", "Mode", true);
    internal static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly ConditionalWeakTable<CilMethodBody, int[]> Heights = [];

    internal static MethodInstanceModel Method(
        string name,
        int token,
        int parameters,
        bool isStatic = true,
        CliTypeIdentity? declaringType = null,
        bool returns = true,
        Func<MethodDefinitionModel, MethodDefinitionModel>? facts = null,
        CliTypeIdentity? parameterType = null)
    {
        var signature = new MethodSignatureModel(returns ? Object : CliTypeIdentity.FromStackKind(CliValueKind.Void),
            [.. Enumerable.Repeat(parameterType ?? Object, parameters)]);
        var definition = new MethodDefinitionModel(new EntityKey(Assembly, 0x06000000 + token), new EntityKey(Assembly, 0x02000001),
            name, isStatic, signature, RelativeVirtualAddress: 0x2000 + token);
        return new(facts is null ? definition : facts(definition), declaringType ?? Object, [], signature);
    }

    internal static CilMethodBody Body(MethodInstanceModel method, params (CilOperation Operation, CilOperand? Operand, int Height)[] rows)
    {
        var body = new CilMethodBody(method.Definition, 8, [], [.. rows.Select(static (row, offset) =>
            new CilInstruction(offset, offset + 1, row.Operation, row.Operand ?? new CilOperand.None()))])
        {
            MethodInstance = method,
        };
        Heights.Add(body, [.. rows.Select(static row => row.Height)]);
        return body;
    }

    // Gives a body a rewrite made from a kit body the entry heights the rewrite has.
    internal static void Written(CilMethodBody body, params int[] heights) => Heights.AddOrUpdate(body, heights);

    internal static (CilOperation, CilOperand?, int) Row(CilOperation operation, int height, CilOperand? operand = null) =>
        (operation, operand, height);

    internal static (CilOperation, CilOperand?, int) Constant(int value, int height) =>
        (CilOperation.LoadInt32, new CilOperand.ConstantI4(value), height);

    internal static (CilOperation, CilOperand?, int) Argument(int index, int height) =>
        (CilOperation.LoadArgument, new CilOperand.Index(index), height);

    internal static (CilOperation, CilOperand?, int) Calls(CilOperation operation, MethodInstanceModel method, int height) =>
        (operation, new CilOperand.MethodInstance(method), height);

    internal static IControlFlowGraphBuilder Graphs() => new ControlFlowGraphBuilderFactory().Create();

    internal static StackSlotOriginAnalyzer Origins() => new(new PushedValueCounter(Resolver.Instance));

    internal static KnownValueBodyAnalyzer Analyzer() =>
        new(Graphs(), new Validator(), Origins(), new ReachingStores(StoredSlots.Arguments));

    // The body read for its values, following the arguments its copy fixes.
    internal static KnownValueBody Analyzed(CilMethodBody body) =>
        Analyzer().Analyze(body, body.MethodInstance?.KnownArguments?.Arguments.Select(static argument => argument.Index) ?? []);

    // The body's graph, validated with its written heights, and its origins.
    internal static (ValidatedControlFlowGraph Validated, StackSlotOrigins Origins) Analyze(CilMethodBody body)
    {
        var validated = new Validator().Validate(Graphs().Build(body));
        return (validated, Origins().Analyze(validated));
    }

    internal static MethodInstanceModel Copy(MethodInstanceModel method, params KnownArgument[] arguments) =>
        method with { KnownArguments = KnownArgumentSet.Of(arguments) };

    internal sealed class Validator : ITypedStackValidator
    {
        // Instructions whose entry stack the validator leaves out, as for code no path reaches.
        internal HashSet<int> Unreached { get; } = [];

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            var heights = Heights.TryGetValue(graph.MethodBody, out var written)
                ? written
                : throw new InvalidOperationException("The body was not written by the kit.");
            return new(
                graph,
                graph.Blocks.ToImmutableDictionary(static block => block.Index, block => Stack(heights[block.StartOffset])),
                graph.MethodBody.Instructions.Where(instruction => !Unreached.Contains(instruction.Offset))
                    .ToImmutableDictionary(static instruction => instruction.Offset, instruction => Stack(heights[instruction.Offset])));
        }

        private static ImmutableArray<CliValueKind> Stack(int height) => [.. Enumerable.Repeat(CliValueKind.ManagedReference, height)];
    }

    internal sealed class Resolver : ICalledMethodResolver
    {
        internal static Resolver Instance { get; } = new();

        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }

    internal sealed class Bodies(params CilMethodBody[] bodies) : ICalleeMethodBodyReader
    {
        internal int Reads { get; private set; }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new NotSupportedException();

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            Reads++;
            body = bodies.FirstOrDefault(candidate => candidate.MethodInstance!.CanonicalName == method.CanonicalName);
            return body is not null;
        }
    }

    // Each declaration's implementation on Square, where it has one.
    internal sealed class Dispatch(params (MethodInstanceModel Declaration, MethodInstanceModel Implementation)[] targets) :
        IDispatchTargetResolver
    {
        internal int Resolves { get; private set; }

        public DispatchTargetModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver)
        {
            Resolves++;
            return receiver == Square &&
                targets.FirstOrDefault(target => target.Declaration.CanonicalName == declaration.CanonicalName) is
                { Implementation: { } implementation }
                ? new(receiver, implementation)
                : null;
        }
    }

    internal static KnownArgumentProfitClassifier Classifier(
        Bodies bodies,
        IDispatchTargetResolver? dispatch = null,
        IKnownDelegateCallResolver? delegateCalls = null) =>
        new(bodies, Analyzer(), new KnownArgumentUseFinder(Resolver.Instance, new BranchOperandCounter(), new LoweredSwitchTestReader()), dispatch ?? new Dispatch(),
            new KnownArgumentCopyClassifier(new CompilerHandledCallClassifier(new Intrinsics())), delegateCalls ?? new DelegateCalls(),
            new Constants());

    // Mode holds 0 to 3 and bool 0 and 1; no other type holds a constant.
    internal sealed class Constants : IKnownConstantDomain
    {
        public bool Admits(CliTypeIdentity parameterType, int value) =>
            parameterType == Mode && value is >= 0 and <= 3 || parameterType == Bool && value is 0 or 1;

        public bool Admits(CliTypeIdentity parameterType) => parameterType == Mode || parameterType == Bool;
    }

    // Reads every body as written: it caches no delegate.
    internal sealed class AsWritten : ICachedDelegateCreationView
    {
        public CilMethodBody AsCreated(CilMethodBody body) => body;
    }

    internal static KnownArgumentValueReader Values() => new(Resolver.Instance, new DelegateMethods(), new Comparers());

    // The getter of a default comparer whose class the kit's selector takes to be Square.
    internal static readonly MethodInstanceModel DefaultGetter = Method("get_Default", 80, 0);

    // Chooses Square for DefaultGetter, and nothing for any other member.
    internal sealed class Comparers : IDefaultComparerSelector
    {
        public DefaultComparer? Select(MethodInstanceModel member) =>
            member.Definition.Key == DefaultGetter.Definition.Key
                ? new(new TypeDefinitionModel(new EntityKey(Assembly, 0x02000030), "Fixture", "Square", false, [], []), Square, [])
                : null;
    }

    // The constructor and Invoke of Compare.
    internal sealed class DelegateMethods : IDelegateMethodClassifier
    {
        public DelegateMethodKind Classify(MethodInstanceModel method) => method.DeclaringType != Comparison
            ? DelegateMethodKind.None
            : method.Definition.Name switch
            {
                ".ctor" => DelegateMethodKind.Constructor,
                "Invoke" => DelegateMethodKind.Invoke,
                _ => DelegateMethodKind.None,
            };
    }

    // A call of Invoke on a delegate over one of the methods calls it directly, loading the target field first when one
    // is given.
    internal sealed class DelegateCalls(params (MethodInstanceModel Method, EntityKey? Target)[] calls) : IKnownDelegateCallResolver
    {
        public KnownDelegateCall? Resolve(KnownDelegateObject value, MethodInstanceModel invoke) =>
            invoke.CanonicalName == Invoke.CanonicalName &&
            calls.FirstOrDefault(call => call.Method.CanonicalName == value.Method.CanonicalName) is { Method: { } method } call
                ? new(method, call.Target,
                    call.Target is not null && !method.Definition.IsStatic && method.DeclaringType.IsValueType ? method.DeclaringType : null)
                : null;
    }

    // Registers the method named "Intrinsic" as a runtime intrinsic.
    internal sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return method.MetadataToken == 0x06000000 + IntrinsicToken;
        }
    }

    internal const int IntrinsicToken = 90;

    // Counts the bodies read.
    internal sealed class CountingAnalyzer(IKnownValueBodyAnalyzer analyzer) : IKnownValueBodyAnalyzer
    {
        internal int Count { get; private set; }

        public KnownValueBody Analyze(CilMethodBody body, IEnumerable<int> arguments)
        {
            Count++;
            return analyzer.Analyze(body, arguments);
        }
    }
}
