// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;

namespace NetWasm.Compiler.Tests.Analysis;

// A method that checks the execution stack is counted as it runs: one that calls RuntimeHelpers' checks, a forwarder of
// one, or EngineStack (whose calls stay where a check was inlined). The checks, their forwarders and EngineStack's own
// methods are not.
public sealed class ExecutionStackCheckClassifierTests
{
    private static readonly EntityKey Helpers = new(Assembly, 0x02000010);
    private static readonly EntityKey Engine = new(Assembly, 0x02000011);
    private static readonly EntityKey Unsafe = new(Assembly, 0x02000012);
    private static readonly EntityKey Elsewhere = new(Assembly, 0x02000013);
    private static readonly EntityKey Fixture = new(Assembly, 0x02000001);

    private static readonly MethodInstanceModel Ensure = In(Helpers, Method("EnsureSufficientExecutionStack", 1, 0, returns: false));
    private static readonly MethodInstanceModel TryEnsure = In(Helpers, Method("TryEnsureSufficientExecutionStack", 2, 0));
    private static readonly MethodInstanceModel HashCode = In(Helpers, Method("GetHashCode", 3, 1));
    private static readonly MethodInstanceModel HasHeadroom = In(Engine, Method("HasHeadroom", 4, 0));
    private static readonly MethodInstanceModel DepthRise = In(Engine, Method("DepthRise", 5, 0));
    private static readonly MethodInstanceModel UnsafeEnsure = In(Unsafe, Method("EnsureSufficientExecutionStack", 6, 0));
    private static readonly MethodInstanceModel ElsewhereEngine = In(Elsewhere, Method("HasHeadroom", 7, 0));
    private static readonly MethodInstanceModel Plain = Method("Plain", 8, 0);

    [Theory]
    [InlineData("Ensure", true)]
    [InlineData("TryEnsure", true)]
    [InlineData("EngineStack", true)]
    [InlineData("Forwarder", true)]
    [InlineData("ForwarderThroughLocal", true)]
    [InlineData("ForwarderOfForwarder", true)]
    [InlineData("FourForwarders", true)]
    [InlineData("FiveForwarders", false)]
    [InlineData("OtherRuntimeHelpersMember", false)]
    [InlineData("SameNameOtherType", false)]
    [InlineData("SameTypeNameOtherNamespace", false)]
    [InlineData("Plain", false)]
    [InlineData("VirtualCall", false)]
    [InlineData("UnresolvedCall", false)]
    [InlineData("NoCalls", false)]
    // What only resembles a forwarder is not one: the method itself is the level that checks, not its caller.
    [InlineData("InstanceForwarder", false)]
    [InlineData("ForwarderWithParameters", false)]
    [InlineData("BodilessForwarder", false)]
    [InlineData("ForwarderWithTwoCalls", false)]
    [InlineData("ForwarderThatComputes", false)]
    [InlineData("ForwarderOfUnresolved", false)]
    [InlineData("ForwarderOfEngineStack", false)]
    [InlineData("ForwarderOfPlain", false)]
    public void ACallerIsCountedWhenItCallsACheck(string callee, bool counted)
    {
        var (target, bodies) = Callee(callee);
        var caller = Method("Caller", 100, 0);
        var body = callee switch
        {
            "VirtualCall" => Body(caller, Calls(CilOperation.CallVirtual, Ensure, 0), Row(CilOperation.Return, 0)),
            "UnresolvedCall" => Body(caller, Row(CilOperation.Call, 0), Row(CilOperation.Return, 0)),
            "NoCalls" => Body(caller, Row(CilOperation.Return, 0)),
            _ => Body(caller, Calls(CilOperation.Call, target!, 0), Row(CilOperation.Return, 0)),
        };

        Assert.Equal(counted, Classifier(bodies).ChecksExecutionStack(caller, body));
    }

    // A method that calls a check but forwards nothing is counted itself.
    [Theory]
    [InlineData("InstanceForwarder")]
    [InlineData("ForwarderWithParameters")]
    [InlineData("ForwarderWithTwoCalls")]
    [InlineData("ForwarderThatComputes")]
    [InlineData("ForwarderOfEngineStack")]
    public void AMethodThatOnlyResemblesAForwarderIsCounted(string name)
    {
        var (method, bodies) = Callee(name);

        Assert.True(Classifier(bodies).ChecksExecutionStack(method!, bodies[0]));
    }

    // The checks themselves, their forwarders and EngineStack run in the level of the method that called them.
    [Fact]
    public void ChecksForwardersAndEngineStackAreNotCounted()
    {
        var forwarder = Forwarder("Forward", 20, TryEnsure);
        var classifier = Classifier(forwarder.Body);

        Assert.False(classifier.ChecksExecutionStack(TryEnsure,
            Body(TryEnsure, Calls(CilOperation.Call, HasHeadroom, 0), Row(CilOperation.Return, 1))));
        Assert.False(classifier.ChecksExecutionStack(forwarder.Method, forwarder.Body));
        Assert.False(classifier.ChecksExecutionStack(HasHeadroom,
            Body(HasHeadroom, Calls(CilOperation.Call, DepthRise, 0), Row(CilOperation.Return, 1))));
        // Answered again from what the classifier kept.
        Assert.False(classifier.ChecksExecutionStack(forwarder.Method, forwarder.Body));
    }

    // A forwarder found at the end of a chain too long to follow is still a forwarder where it is called directly.
    [Fact]
    public void AForwarderBeyondTheChainsReachIsStillOneCalledDirectly()
    {
        var chain = Chain(5);
        var classifier = Classifier([.. chain.Select(static link => link.Body)]);
        var caller = Method("Caller", 101, 0);

        Assert.False(classifier.ChecksExecutionStack(caller,
            Body(caller, Calls(CilOperation.Call, chain[^1].Method, 0), Row(CilOperation.Return, 0))));
        Assert.True(classifier.ChecksExecutionStack(caller,
            Body(caller, Calls(CilOperation.Call, chain[0].Method, 0), Row(CilOperation.Return, 0))));
        Assert.False(classifier.ChecksExecutionStack(chain[0].Method, chain[0].Body));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var types = new Types();
        var bodies = new Bodies();
        var classifier = Classifier();

        Assert.Throws<ArgumentNullException>(() => new ExecutionStackCheckClassifier(null!, Resolver.Instance, bodies));
        Assert.Throws<ArgumentNullException>(() => new ExecutionStackCheckClassifier(types, null!, bodies));
        Assert.Throws<ArgumentNullException>(() => new ExecutionStackCheckClassifier(types, Resolver.Instance, null!));
        Assert.Throws<ArgumentNullException>(() => classifier.ChecksExecutionStack(null!, Body(Plain)));
        Assert.Throws<ArgumentNullException>(() => classifier.ChecksExecutionStack(Plain, null!));
    }

    private static (MethodInstanceModel? Target, CilMethodBody[] Bodies) Callee(string name)
    {
        switch (name)
        {
            case "Ensure": return (Ensure, []);
            case "TryEnsure": return (TryEnsure, []);
            case "EngineStack": return (DepthRise, []);
            case "OtherRuntimeHelpersMember": return (HashCode, []);
            case "SameNameOtherType": return (UnsafeEnsure, []);
            case "SameTypeNameOtherNamespace": return (ElsewhereEngine, []);
            case "Plain": return (Plain, [Body(Plain, Row(CilOperation.Return, 0))]);
            case "VirtualCall" or "UnresolvedCall" or "NoCalls": return (null, []);
            case "Forwarder":
                var forwarder = Forwarder("Forward", 20, TryEnsure);
                return (forwarder.Method, [forwarder.Body]);
            case "ForwarderThroughLocal":
                var local = Method("Forward", 21, 0);
                return (local, [Body(local, Row(CilOperation.Nop, 0), Calls(CilOperation.Call, TryEnsure, 0),
                    Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)), Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(4)),
                    Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)), Row(CilOperation.Return, 1))]);
            case "ForwarderOfForwarder":
                var inner = Forwarder("Inner", 22, Ensure);
                var outer = Forwarder("Outer", 23, inner.Method);
                return (outer.Method, [inner.Body, outer.Body]);
            case "FourForwarders":
                var four = Chain(4);
                return (four[^1].Method, [.. four.Select(static link => link.Body)]);
            case "FiveForwarders":
                var five = Chain(5);
                return (five[^1].Method, [.. five.Select(static link => link.Body)]);
            case "InstanceForwarder":
                var instance = Method("Forward", 24, 0, isStatic: false);
                return (instance, [Body(instance, Calls(CilOperation.Call, TryEnsure, 0), Row(CilOperation.Return, 1))]);
            case "ForwarderWithParameters":
                var parameters = Method("Forward", 25, 1);
                return (parameters, [Body(parameters, Calls(CilOperation.Call, TryEnsure, 0), Row(CilOperation.Return, 1))]);
            case "BodilessForwarder": return (Method("Forward", 26, 0), []);
            case "ForwarderWithTwoCalls":
                var twice = Method("Forward", 27, 0);
                return (twice, [Body(twice, Calls(CilOperation.Call, Ensure, 0), Calls(CilOperation.Call, TryEnsure, 0),
                    Row(CilOperation.Return, 1))]);
            case "ForwarderThatComputes":
                var computes = Method("Forward", 28, 0);
                return (computes, [Body(computes, Calls(CilOperation.Call, TryEnsure, 0), Constant(1, 1),
                    Row(CilOperation.Pop, 2), Row(CilOperation.Return, 1))]);
            case "ForwarderOfUnresolved":
                var unresolved = Method("Forward", 29, 0);
                return (unresolved, [Body(unresolved, Row(CilOperation.Call, 0), Row(CilOperation.Return, 1))]);
            case "ForwarderOfEngineStack":
                var engine = Forwarder("Forward", 30, HasHeadroom);
                return (engine.Method, [engine.Body]);
            case "ForwarderOfPlain":
                var plain = Forwarder("Forward", 31, Plain);
                return (plain.Method, [plain.Body, Body(Plain, Row(CilOperation.Return, 0))]);
            default: throw new ArgumentOutOfRangeException(nameof(name));
        }
    }

    // A chain of forwarders, the first forwarding TryEnsureSufficientExecutionStack and each next the one before.
    private static (MethodInstanceModel Method, CilMethodBody Body)[] Chain(int length)
    {
        var chain = new (MethodInstanceModel Method, CilMethodBody Body)[length];
        for (var index = 0; index < length; index++)
        {
            chain[index] = Forwarder($"Forward{index}", 40 + index, index == 0 ? TryEnsure : chain[index - 1].Method);
        }
        return chain;
    }

    private static (MethodInstanceModel Method, CilMethodBody Body) Forwarder(string name, int token, MethodInstanceModel target)
    {
        var method = Method(name, token, 0);
        return (method, Body(method, Calls(CilOperation.Call, target, 0), Row(CilOperation.Return, 1)));
    }

    private static MethodInstanceModel In(EntityKey type, MethodInstanceModel method) => method with
    {
        Definition = method.Definition with { DeclaringType = type },
    };

    private static ExecutionStackCheckClassifier Classifier(params CilMethodBody[] bodies) =>
        new(new Types(), Resolver.Instance, new Bodies(bodies));

    private sealed class Types : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => key switch
        {
            _ when key == Helpers => Type(key, "System.Runtime.CompilerServices", "RuntimeHelpers"),
            _ when key == Engine => Type(key, "System.Runtime.CompilerServices", "EngineStack"),
            _ when key == Unsafe => Type(key, "System.Runtime.CompilerServices", "Unsafe"),
            _ when key == Elsewhere => Type(key, "Fixture", "EngineStack"),
            _ when key == Fixture => Type(key, "Fixture", "Program"),
            _ => throw new KeyNotFoundException(key.ToString()),
        };

        private static TypeDefinitionModel Type(EntityKey key, string @namespace, string name) =>
            new(key, @namespace, name, false, [], []);
    }
}
