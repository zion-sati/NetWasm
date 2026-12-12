// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class CallArgumentConstantCollectorTests
{
    [Fact]
    public void RejectsAStackSnapshotShorterThanTheResolvedCallSignature()
    {
        var caller = Method();
        var body = Body(Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(Method(2))),
            Instruction(1, CilOperation.Return)) with
        { Method = caller.Definition, MethodInstance = caller };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var entries = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty.Add(0, [CliValueKind.ManagedReference]);
        var managed = new ManagedMethodBody(caller, new(graph,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, entries));

        Assert.Throws<InvalidOperationException>(() =>
            AsCollector(Collector()).Collect(managed, NonNullCalls.None));
    }

    [Fact]
    public void RejectsMissingResolverAndBody()
    {
        Assert.Throws<ArgumentNullException>(() => new CallArgumentConstantCollector(null!, Flow(), Constants()));
        Assert.Throws<ArgumentNullException>(() => AsCollector(Collector()).Collect(null!, NonNullCalls.None));
        Assert.Throws<ArgumentNullException>(() => AsCollector(Collector()).Collect(Managed(), null!));
    }

    [Fact]
    public void PreservesConstantsThroughDupAndPopWithoutInferringUnreachableCalls()
    {
        var target = Method(2);
        var caller = Method();
        var body = Body(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.Duplicate),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.LoadNull),
            Instruction(4, CilOperation.Call, new CilOperand.MethodInstance(target)),
            Instruction(5, CilOperation.Return),
            Instruction(6, CilOperation.Call, new CilOperand.MethodInstance(target)),
            Instruction(7, CilOperation.Return)) with
        { Method = caller.Definition, MethodInstance = caller };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        int[] depths = [0, 1, 2, 1, 2, 1];
        var stacks = depths.Select((count, offset) => KeyValuePair.Create(offset,
            Enumerable.Repeat(CliValueKind.ManagedReference, count).ToImmutableArray())).ToImmutableDictionary();
        var managed = new ManagedMethodBody(caller, new(graph,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, stacks));

        var call = Assert.Single(AsCollector(Collector()).Collect(managed, NonNullCalls.None));

        Assert.Same(target, call.Method);
        Assert.Equal(2, call.Arguments.Length);
        Assert.All(call.Arguments, value => Assert.IsType<ScalarConstant.Null>(value));
    }

    [Fact]
    public void RetainsLiteralArgumentsBetweenUnknownValueAndProvider()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4,
            CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference);
        var target = Method(2) with { Signature = signature };
        target = target with { Definition = target.Definition with { Signature = signature } };
        var caller = Method();
        var callerSignature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedReference);
        caller = caller with { Definition = caller.Definition with { Signature = callerSignature }, Signature = callerSignature };
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(2, CilOperation.LoadNull),
            Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(4, CilOperation.Call, new CilOperand.MethodInstance(target)),
            Instruction(5, CilOperation.Return)) with
        { Method = caller.Definition, MethodInstance = caller };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        int[] depths = [0, 1, 2, 3, 4, 1];
        var stacks = depths.Select((count, offset) =>
            KeyValuePair.Create(offset, Enumerable.Repeat(CliValueKind.I4, count).ToImmutableArray())).ToImmutableDictionary();
        var method = new ManagedMethodBody(caller, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, stacks));
        var collector = AsCollector(Collector());

        var call = Assert.Single(collector.Collect(method, NonNullCalls.None));

        Assert.Same(target, call.Method);
        Assert.Collection(call.Arguments,
            Assert.Null,
            value => Assert.Equal(new ScalarConstant.Int32(0), value),
            value => Assert.IsType<ScalarConstant.Null>(value),
            Assert.Null);
        // The caller's own parameters are passed on unchanged, so the call says which.
        Assert.Equal([0, -1, -1, 1], call.ForwardedParameters);
    }

    // A parameter the caller stores to, or takes the address of, may not hold its caller's value, so passing it on
    // forwards nothing; a call that forwards nothing leaves ForwardedParameters default.
    [Fact]
    public void AParameterTheCallerChangesIsNotForwarded()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        var target = Method(2) with { Signature = signature };
        target = target with { Definition = target.Definition with { Signature = signature } };
        var caller = Method();
        caller = caller with { Definition = caller.Definition with { Signature = signature }, Signature = signature };
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            Instruction(1, CilOperation.StoreArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(3, CilOperation.Call, new CilOperand.MethodInstance(target)),
            Instruction(4, CilOperation.Return)) with
        { Method = caller.Definition, MethodInstance = caller };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        int[] depths = [0, 1, 0, 1, 1];
        var stacks = depths.Select((count, offset) =>
            KeyValuePair.Create(offset, Enumerable.Repeat(CliValueKind.I4, count).ToImmutableArray())).ToImmutableDictionary();
        var method = new ManagedMethodBody(caller, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, stacks));

        var call = Assert.Single(AsCollector(Collector()).Collect(method, NonNullCalls.None));

        Assert.True(call.ForwardedParameters.IsDefault);
    }

    // A select whose condition is a literal passes the value it picks: the literal, or the caller's parameter it forwards.
    // An unknown condition passes nothing known.
    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("unknown")]
    public void ASelectOnALiteralConditionPassesTheValueItPicks(string condition)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        var target = Method(2) with { Signature = signature };
        target = target with { Definition = target.Definition with { Signature = signature } };
        var caller = Method();
        var callerSignature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.I4);
        caller = caller with { Definition = caller.Definition with { Signature = callerSignature }, Signature = callerSignature };
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(4)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            condition == "unknown"
                ? Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(1))
                : Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(condition == "true" ? 1 : 0)),
            Instruction(3, CilOperation.Select),
            Instruction(4, CilOperation.Call, new CilOperand.MethodInstance(target)),
            Instruction(5, CilOperation.Return)) with
        { Method = caller.Definition, MethodInstance = caller };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        int[] depths = [0, 1, 2, 3, 1, 1];
        var stacks = depths.Select((count, offset) =>
            KeyValuePair.Create(offset, Enumerable.Repeat(CliValueKind.I4, count).ToImmutableArray())).ToImmutableDictionary();
        var method = new ManagedMethodBody(caller, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, stacks));

        var call = Assert.Single(AsCollector(Collector()).Collect(method, NonNullCalls.None));

        Assert.Equal(condition == "true" ? new ScalarConstant.Int32(4) : null, Assert.Single(call.Arguments));
        if (condition == "false") Assert.Equal([0], call.ForwardedParameters);
        else Assert.True(call.ForwardedParameters.IsDefault);
    }

    // A call to methods that return no null passes on a reference that is not null, from a static factory or an instance
    // one (whose receiver it pops too); a call nothing says that of passes nothing known.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ACallThatReturnsNoNullPassesOnAReference(bool returnsNoNull, bool isStatic)
    {
        var factorySignature = MethodSignatureModel.Create(CliValueKind.ManagedReference);
        var factory = Method(3) with { Signature = factorySignature };
        factory = factory with { Definition = factory.Definition with { Signature = factorySignature, IsStatic = isStatic } };
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference);
        var target = Method(2) with { Signature = signature };
        target = target with { Definition = target.Definition with { Signature = signature } };
        var caller = Method();
        var receiver = isStatic ? 0 : 1;
        var body = Body([
            .. isStatic ? Array.Empty<CilInstruction>() : [Instruction(0, CilOperation.LoadNull)],
            Instruction(receiver, CilOperation.Call, new CilOperand.MethodInstance(factory)),
            Instruction(receiver + 1, CilOperation.Call, new CilOperand.MethodInstance(target)),
            Instruction(receiver + 2, CilOperation.Return)]) with
        { Method = caller.Definition, MethodInstance = caller };
        var managed = Managed(caller, body, [.. isStatic ? Array.Empty<int>() : [0], receiver, 1, 1]);
        var nonNull = new NonNullCalls(
            returnsNoNull ? ImmutableHashSet.Create(factory.CanonicalName) : ImmutableHashSet<string>.Empty,
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty);

        var calls = AsCollector(Collector()).Collect(managed, nonNull);

        Assert.Equal(returnsNoNull ? new ScalarConstant.NonNull() : null, Assert.Single(calls[1].Arguments));
    }

    // The address of a local, argument, static, array element (of either kind) or field, or of a box's value, is never
    // null, whatever the instruction popped to make it; one loaded from a local, or offset from such an address, may be.
    [Theory]
    [InlineData("local", true)]
    [InlineData("argument", true)]
    [InlineData("static", true)]
    [InlineData("field", true)]
    [InlineData("element", true)]
    [InlineData("rectangular", true)]
    [InlineData("unbox", true)]
    [InlineData("loaded", false)]
    [InlineData("offset", false)]
    public void AnAddressNoInstructionCanMakeNullIsPassedNonNull(string shape, bool nonNull)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedAddress);
        var target = Method(2) with { Signature = signature };
        target = target with { Definition = target.Definition with { Signature = signature } };
        var caller = Method();
        CilOperation[] address = shape switch
        {
            "local" => [CilOperation.LoadLocalAddress],
            "argument" => [CilOperation.LoadArgumentAddress],
            "static" => [CilOperation.LoadStaticFieldAddress],
            "field" => [CilOperation.LoadNull, CilOperation.LoadFieldAddress],
            "element" => [CilOperation.LoadNull, CilOperation.LoadInt32, CilOperation.LoadArrayElementAddress],
            "rectangular" => [CilOperation.LoadNull, CilOperation.LoadInt32, CilOperation.LoadInt32,
                CilOperation.LoadRectangularArrayElementAddress],
            "unbox" => [CilOperation.LoadNull, CilOperation.Unbox],
            "loaded" => [CilOperation.LoadLocal],
            _ => [CilOperation.LoadLocalAddress, CilOperation.LoadInt32, CilOperation.Add],
        };
        CilOperand Operand(CilOperation operation) => operation switch
        {
            CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress or CilOperation.LoadLocal => new CilOperand.Index(0),
            CilOperation.LoadInt32 => new CilOperand.ConstantI4(1),
            _ => new CilOperand.None(),
        };
        var body = Body([
            .. address.Select((operation, offset) => Instruction(offset, operation, Operand(operation))),
            Instruction(address.Length, CilOperation.Call, new CilOperand.MethodInstance(target)),
            Instruction(address.Length + 1, CilOperation.Return)]) with
        { Method = caller.Definition, MethodInstance = caller };
        // Each push of the address's operands deepens the stack by one; the address's own instruction leaves one.
        int[] depths = shape switch
        {
            "field" or "unbox" => [0, 1, 1, 1],
            "element" => [0, 1, 2, 1, 1],
            "rectangular" => [0, 1, 2, 3, 1, 1],
            "offset" => [0, 1, 2, 1, 1],
            _ => [0, 1, 1],
        };

        var calls = AsCollector(Collector()).Collect(Managed(caller, body, depths), NonNullCalls.None);

        Assert.Equal(nonNull ? new ScalarConstant.NonNull() : null, Assert.Single(Assert.Single(calls).Arguments));
    }

    // A void call pushes nothing, whatever is said of it.
    [Fact]
    public void AVoidCallPassesNothingOn()
    {
        var voidSignature = MethodSignatureModel.Create(CliValueKind.Void);
        var action = Method(3) with { Signature = voidSignature };
        action = action with { Definition = action.Definition with { Signature = voidSignature } };
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference);
        var target = Method(2) with { Signature = signature };
        target = target with { Definition = target.Definition with { Signature = signature } };
        var caller = Method();
        var body = Body(
            Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(action)),
            Instruction(1, CilOperation.LoadNull),
            Instruction(2, CilOperation.Call, new CilOperand.MethodInstance(target)),
            Instruction(3, CilOperation.Return)) with
        { Method = caller.Definition, MethodInstance = caller };
        var nonNull = new NonNullCalls(ImmutableHashSet.Create(action.CanonicalName), ImmutableDictionary<string, DispatchCallSiteModel>.Empty);

        var calls = AsCollector(Collector()).Collect(Managed(caller, body, [0, 0, 1, 1]), nonNull);

        Assert.IsType<ScalarConstant.Null>(Assert.Single(calls[1].Arguments));
    }

    [Fact]
    public void RejectsAStackShorterThanAReceiverOfACallThatReturnsNoNull()
    {
        var factorySignature = MethodSignatureModel.Create(CliValueKind.ManagedReference);
        var factory = Method(3) with { Signature = factorySignature };
        factory = factory with { Definition = factory.Definition with { Signature = factorySignature, IsStatic = false } };
        var caller = Method();
        var body = Body(
            Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(factory)),
            Instruction(1, CilOperation.Return)) with
        { Method = caller.Definition, MethodInstance = caller };
        var nonNull = new NonNullCalls(ImmutableHashSet.Create(factory.CanonicalName), ImmutableDictionary<string, DispatchCallSiteModel>.Empty);

        Assert.Throws<InvalidOperationException>(() =>
            AsCollector(Collector()).Collect(Managed(caller, body, [0, 1]), nonNull));
    }

    // A virtual call is recorded with its dispatch site; a constrained one names none, which an empty key marks.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AVirtualCallNamesItsSiteUnlessConstrained(bool constrained)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference);
        var target = Method(2) with { Signature = signature };
        target = target with { Definition = target.Definition with { Signature = signature, IsStatic = false, IsVirtual = true } };
        var caller = Method();
        var body = Body(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.LoadNull),
            Instruction(2, constrained ? CilOperation.Constrained : CilOperation.Nop,
                constrained ? new CilOperand.TypeIdentity(target.DeclaringType) : null),
            Instruction(3, CilOperation.CallVirtual, new CilOperand.MethodInstance(target)),
            Instruction(4, CilOperation.Return)) with
        { Method = caller.Definition, MethodInstance = caller };

        var call = Assert.Single(AsCollector(Collector()).Collect(Managed(caller, body, [0, 1, 2, 2, 0]), NonNullCalls.None));

        Assert.Equal(constrained ? string.Empty : $"{caller.CanonicalName}@00000003", call.DispatchSite);
    }

    // "" converted to ReadOnlySpan<char> passes an empty span. Another string, a value no ldstr loaded, or a call the
    // resolver cannot name (its stack is unmodeled until the next validated entry) passes nothing known.
    [Theory]
    [InlineData("empty")]
    [InlineData("another string")]
    [InlineData("not a string")]
    [InlineData("unresolved")]
    public void OnlyTheEmptyStringConvertedToASpanPassesAnEmptySpan(string shape)
    {
        var span = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "ReadOnlySpan`1", true),
            [CliTypeIdentity.Primitive("char", CliValueKind.I4)]);
        var convertSignature = MethodSignatureModel.Create(CliValueKind.ValueType, CliValueKind.ManagedReference);
        var convert = Method(3) with { DeclaringType = span, Signature = convertSignature };
        convert = convert with { Definition = convert.Definition with { Name = "op_Implicit", Signature = convertSignature } };
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ValueType);
        var target = Method(2) with { Signature = signature };
        target = target with { Definition = target.Definition with { Signature = signature } };
        var caller = Method();
        var body = Body(
            shape switch
            {
                "another string" => Instruction(0, CilOperation.LoadString, new CilOperand.UserString("x")),
                "not a string" => Instruction(0, CilOperation.LoadNull),
                _ => Instruction(0, CilOperation.LoadString, new CilOperand.UserString("")),
            },
            Instruction(1, CilOperation.Call, shape == "unresolved" ? new CilOperand.None() : new CilOperand.MethodInstance(convert)),
            Instruction(2, CilOperation.Call, new CilOperand.MethodInstance(target)),
            Instruction(3, CilOperation.Return)) with
        { Method = caller.Definition, MethodInstance = caller };
        var nonNull = new NonNullCalls(ImmutableHashSet<string>.Empty, ImmutableDictionary<string, DispatchCallSiteModel>.Empty);

        var calls = AsCollector(Collector()).Collect(Managed(caller, body, [0, 1, 1, 1]), nonNull);

        var argument = Assert.Single(calls.Single(call => call.Method == target).Arguments);
        if (shape == "empty") Assert.IsType<ScalarConstant.EmptySpan>(argument);
        else Assert.Null(argument);
    }

    // A method of one return, for argument checks.
    private static ManagedMethodBody Managed()
    {
        var caller = Method();
        return Managed(caller, Body(Instruction(0, CilOperation.Return)) with { Method = caller.Definition, MethodInstance = caller }, [0]);
    }

    // The body with the given stack depths at its instructions, by offset.
    private static ManagedMethodBody Managed(MethodInstanceModel method, CilMethodBody body, int[] depths)
    {
        var stacks = depths.Select((count, offset) =>
            KeyValuePair.Create(offset, Enumerable.Repeat(CliValueKind.ManagedReference, count).ToImmutableArray())).ToImmutableDictionary();
        return new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, stacks));
    }

    private static ICallArgumentConstantCollector AsCollector(ICallArgumentConstantCollector collector) => collector;

    private static CallArgumentConstantCollector Collector() => new(new MethodFacts(), Flow(), Constants());

    private static ConstantValueFlow Constants() => new(new StackEffectResolver(new MethodFacts()));

    private static NonNullValueFlow Flow() => new(new MethodFacts(), new StackEffectResolver(new MethodFacts()));
}
