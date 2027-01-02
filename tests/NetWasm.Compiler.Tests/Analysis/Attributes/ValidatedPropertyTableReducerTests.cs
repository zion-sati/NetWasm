// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Attributes;

public sealed class ValidatedPropertyTableReducerTests
{
    private static readonly AssemblyIdentity Assembly = new("ValidatedTableReducerTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly MethodInstanceModel Of = Method("Of", 1, Text);
    private static readonly MethodInstanceModel GetValue = Method("GetValue", 2, Text, Text, Int32);
    private static readonly MethodInstanceModel UnattributedOf = Method("UnattributedOf", 3, Text);
    private static readonly MethodInstanceModel Ordinary = Method("Ordinary", 4);

    private readonly Steps _steps = new();

    [Fact]
    public void AnswersEachCallWithTheTypesThatHaveAnEntry()
    {
        var caller = Body(10, Of, Ordinary, GetValue, UnattributedOf);
        caller = Asking(caller, Type("Earlier"));
        _steps.Without.Add(Type("Plain"));

        var reduced = Reducer().Reduce(Program([Type("Second"), Type("Plain")], [Type("First"), Type("Second")], caller), ReachabilityRoots.Empty);

        var body = Assert.Single(reduced);
        Assert.Equal(caller.Method.CanonicalName, body.Key);
        Assert.True(body.Value.OptimizesAgain);
        Assert.Equal([Type("Earlier"), Type("Validation"), Type("Display")], body.Value.AskedAttributes);
        Assert.Equal([new(MemberLookupKind.Method, "Earlier"), new(MemberLookupKind.Field, "Set"), new(MemberLookupKind.Property, null)], body.Value.AskedMembers);
        Assert.Equal(
        [
            (ValidatedPropertyTableCall.Of, 1, 0),
            (ValidatedPropertyTableCall.GetValue, 3, 1),
            (ValidatedPropertyTableCall.UnattributedOf, 1, 2),
        ], _steps.Built.Select(built => (built.Call, built.Arguments.Length, built.FirstLocal)));
        Assert.All(_steps.Built, built => Assert.Equal([Type("First"), Type("Second")], built.Cases.Select(plan => plan.Type)));
        Assert.Equal([0, 2, 3], Assert.Single(_steps.Replaced).Order());
        Assert.Equal(["First", "Plain", "Second"], _steps.Planned);
    }

    [Fact]
    public void ReadsNoTypeWithoutACall()
    {
        var reduced = Reducer().Reduce(Program([Type("First")], [], Body(10, Ordinary)), ReachabilityRoots.Empty);

        Assert.Empty(reduced);
        Assert.Empty(_steps.Planned);
    }

    [Fact]
    public void AnswersAgainFromTheMethodsOwnBodyWhenTheTypesGrow()
    {
        var reducer = Reducer();
        var caller = Body(10, Of);
        var lowered = Assert.Single(reducer.Reduce(Program([Type("First")], [], caller), ReachabilityRoots.Empty)).Value;
        var current = Body(10, Ordinary);

        // The body carries the answer: with the same types it is left as it is.
        Assert.Empty(reducer.Reduce(Program([Type("First")], [], current), ReachabilityRoots.Empty));
        var again = reducer.Reduce(Program([Type("First"), Type("Second")], [], current), ReachabilityRoots.Empty);

        Assert.NotSame(lowered, Assert.Single(again).Value);
        Assert.Equal([caller.Body, caller.Body], _steps.Rewritten);
        Assert.Equal(["First", "Second"], _steps.Planned);
    }

    [Fact]
    public void AnswersABodyThatHasTheCallBack()
    {
        var reducer = Reducer();
        reducer.Reduce(Program([Type("First")], [], Body(10, Of)), ReachabilityRoots.Empty);
        var restored = Body(10, Ordinary, Of);

        Assert.Single(reducer.Reduce(Program([Type("First")], [], restored), ReachabilityRoots.Empty));

        Assert.Same(restored.Body, _steps.Rewritten[^1]);
    }

    [Fact]
    public void RequiresItsArguments()
    {
        Assert.Throws<ArgumentNullException>(() => Reducer().Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => Reducer().Reduce(Program([], []), null!));
    }

    private ValidatedPropertyTableReducer Reducer() =>
        new(_steps, Of.Definition.Key, GetValue.Definition.Key, UnattributedOf.Definition.Key, [Type("Validation"), Type("Display")], _steps, _steps, _steps);

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(Assembly, "Test", name, isValueType: false);

    private static MethodInstanceModel Method(string name, int token, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(Text, [.. parameters]);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, 0x06000000 + token), new EntityKey(Assembly, 0x02000001), name, true,
            signature, 1), Type("Owner"), [], signature);
    }

    // The method after another query of it became a switch.
    private static ManagedMethodBody Asking(ManagedMethodBody method, CliTypeIdentity asked)
    {
        var graph = ((IControlFlowGraphBuilderFactory)new ControlFlowGraphBuilderFactory()).Create().Build(method.Body with { AskedAttributes = [asked], AskedMembers = [new(MemberLookupKind.Method, "Earlier")] });
        return new(method.Method, method.ControlFlow with { Graph = graph });
    }

    private static ManagedMethodBody Body(int token, params MethodInstanceModel[] calls)
    {
        var method = Method("Caller", token);
        return ValidationTestData.ManagedMethodBody(
        [
            .. calls.Select((call, offset) => new CilInstruction(offset, offset + 1, CilOperation.Call, new CilOperand.MethodInstance(call))),
            new CilInstruction(calls.Length, calls.Length + 1, CilOperation.Return, new CilOperand.None()),
        ], method.Definition, method);
    }

    // Each body is in both of the program's maps, as a constructed one may be named by either.
    private static ReachableProgram Program(ImmutableHashSet<CliTypeIdentity> runtimeTypes, ImmutableArray<CliTypeIdentity> allocated,
        params ManagedMethodBody[] bodies) =>
        new(null, bodies.ToImmutableDictionary(body => body.Method.Definition.Key).ToProgramDictionary(), [], [], [], [], [], [], [], [], [])
        {
            ConstructedMethods = bodies.ToImmutableDictionary(body => body.Method.CanonicalName).ToProgramDictionary(),
            RuntimeTypes = runtimeTypes,
            AllocatedTypes = allocated,
        };

    private sealed class Steps : ICalledMethodResolver, IValidatedTypePlanner, IValidatedPropertyTableCilBuilder, IAttributeQueryBodyRewriter
    {
        public HashSet<CliTypeIdentity> Without { get; } = [];

        public List<string> Planned { get; } = [];

        public List<(ValidatedPropertyTableCall Call, ImmutableArray<ValidatedTypePlan> Cases, ImmutableArray<CliTypeIdentity> Arguments,
            int FirstLocal)> Built
        { get; } = [];

        public List<IEnumerable<int>> Replaced { get; } = [];

        public List<CilMethodBody> Rewritten { get; } = [];

        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;

        public ValidatedTypePlan? Plan(CliTypeIdentity type)
        {
            Planned.Add(type.FullName!.Split('.')[^1]);
            return Without.Contains(type) ? null : new(type, [], [], []);
        }

        public AttributeCilFragment Build(ValidatedPropertyTableCall call, ImmutableArray<ValidatedTypePlan> cases,
            ImmutableArray<CliTypeIdentity> arguments, int firstLocal)
        {
            Built.Add((call, cases, arguments, firstLocal));
            return new([], [Text], 1);
        }

        public CilMethodBody Rewrite(CilMethodBody body, ImmutableDictionary<int, AttributeCilFragment> replacements)
        {
            Rewritten.Add(body);
            Replaced.Add(replacements.Keys);
            return body with { AskedMembers = [.. body.AskedMembers, new(MemberLookupKind.Field, "Set")] };
        }
    }
}
