// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class RuntimeTypeMethodLookupReducerTests
{
    private static readonly CliTypeIdentity SystemType = CliTypeIdentity.Named(new("System.Private.CoreLib"), "System", "Type", isValueType: false);
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(LookupWorld.Assembly, "Test", "Box", isValueType: false);
    private static readonly MethodInstanceModel GetField = Method("GetField", SystemType, LookupWorld.Text);

    private readonly Lookup _lookup = new();

    // typeof(Box).GetField("Value"): the name goes, the receiver stays for the answer.
    [Fact]
    public void AnAnsweredLookupLosesItsArgumentsAndItsCall()
    {
        var caller = Method("Caller", Box);

        var reduced = Reduce(Program((caller, Calling(GetField))));

        var body = reduced[caller.CanonicalName];
        Assert.Same(Lookup.Rewritten.Instructions[0], body.Instructions[0]);
        Assert.Equal([new(MemberLookupKind.Field, "Value")], body.AskedMembers);
        Assert.Equal([2, 3], _lookup.Replacements!.Keys.Order());
        Assert.Equal([CilOperation.Nop], _lookup.Replacements[2].Instructions.Select(instruction => instruction.Operation));
        Assert.Same(Lookup.Answer, _lookup.Replacements[3]);
        Assert.Equal((3, 1, 0), _lookup.Asked);
    }

    // An edit may add what was not found, and an answer stays in the code when the method's other lookups are answered later.
    [Fact]
    public void ALookupThatFoundNothingIsKnownBesideTheEarlierOnes()
    {
        var caller = Method("Caller", Box);
        var earlier = new AskedMember(MemberLookupKind.Method, "Earlier");
        _lookup.Found = null;
        var code = Calling(GetField).Body with { AskedMembers = [earlier] };

        var reduced = Reduce(TypeSwitches.TypeSwitchFoldTestSupport.ProgramOf([TypeSwitches.TypeSwitchFoldTestSupport.Managed(caller, code)]));

        Assert.Equal([earlier, new(MemberLookupKind.Field, "Value")], reduced[caller.CanonicalName].AskedMembers);
    }

    [Fact]
    public void ALookupReadWithAnUnknownPartKeepsItsCall()
    {
        foreach (var unknown in Enum.GetValues<Part>().Skip(1).Where(static part => part != Part.Member))
        {
            _lookup.Unknown = unknown;
            Assert.Empty(Reduce(Program((Method("Caller", Box), Calling(GetField)))));
        }
        Assert.Null(_lookup.Replacements);
    }

    // It may get an answer when an edit adds or removes a member.
    [Fact]
    public void ALookupWithAChoiceKeepsItsCallAndIsNotedOnce()
    {
        _lookup.Unknown = Part.Member;
        var caller = Method("Caller", Box);
        var code = Calling(GetField).Body;

        var noted = Assert.Single(Reduce(Of(code))).Value;

        Assert.Equal(code.Instructions, noted.Instructions);
        Assert.Equal([new(MemberLookupKind.Field, "Value")], noted.AskedMembers);
        Assert.Empty(Reduce(Of(noted)));
        Assert.Null(_lookup.Replacements);

        ReachableProgram Of(CilMethodBody body) => TypeSwitches.TypeSwitchFoldTestSupport.ProgramOf([TypeSwitches.TypeSwitchFoldTestSupport.Managed(caller, body)]);
    }

    [Fact]
    public void AMethodWithoutALookupIsNotRead()
    {
        Assert.Empty(Reduce(Program((Method("Caller", Box), Calling(Method("GetField", Box, LookupWorld.Text))))));
        Assert.Equal(0, _lookup.Validated);
    }

    [Fact]
    public void AConstructedMethodIsReducedToo()
    {
        var plain = Method("Caller", Box);
        var constructed = Method("Constructed", Box);
        var program = Program((plain, Calling(GetField)));
        program = program with
        {
            ConstructedMethods = Program((constructed, Calling(GetField)), (plain, Calling(GetField))).Methods.Values
            .Select(body => KeyValuePair.Create(body.Method.CanonicalName, body)).ToImmutableDictionary().ToProgramDictionary()
        };

        Assert.Equal([plain.CanonicalName, constructed.CanonicalName], Reduce(program).Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => Reducer().Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => Reducer().Reduce(Program(), null!));
    }

    private ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program) => Reducer().Reduce(program, ReachabilityRoots.Empty);

    private RuntimeTypeMethodLookupReducer Reducer() =>
        new(_lookup, new ControlFlowGraphBuilderFactory().Create(), _lookup, _lookup, _lookup, _lookup, _lookup, _lookup);

    private static ReachableProgram Program(params (MethodInstanceModel Method, LookupCode Code)[] methods) =>
        TypeSwitches.TypeSwitchFoldTestSupport.ProgramOf([.. methods.Select(method =>
            TypeSwitches.TypeSwitchFoldTestSupport.Managed(method.Method, method.Code.Body))]);

    private static LookupCode Calling(MethodInstanceModel method) => new LookupCode().Type(Box).Name("Value").Call(method, pops: 2)
        .Add(CilOperation.Return, pops: 1, pushes: 0);

    private static MethodInstanceModel Method(string name, CliTypeIdentity owner, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(LookupWorld.Object, [.. parameters]);
        return new(new(new(LookupWorld.Assembly, 0x06000000 + name.Length), new(LookupWorld.Assembly, 0x02000001), name, name.StartsWith('C'), signature, 1),
            owner, [], signature);
    }

    internal enum Part
    {
        None,
        Stack,
        Arguments,
        Receiver,
        Member,
    }

    // Answers every lookup, unless a part of it is unknown.
    private sealed class Lookup : ICalledMethodResolver, ITypedStackValidator, IConstantLookupReader, ILookupReceiverReader,
        IMemberLookupResolver, ILookupAnswerWriter, IAttributeQueryBodyRewriter
    {
        public static readonly AttributeCilFragment Answer = new([], [], 7);
        public static readonly CilMethodBody Rewritten = new LookupCode().Null().Body;
        private static readonly MemberLookup Read1 = Lookups.Of(MemberLookupKind.Field, "Value", LookupFlags.Default);
        private static readonly LookupMember Member = new(Box, null, null, false, LookupWorld.Int, []);

        public Part Unknown { get; set; }

        public LookupMember? Found { get; set; } = Member;

        public int Validated { get; private set; }

        // The call, and the slots its arguments and its receiver were read from.
        public (int Call, int Arguments, int Receiver) Asked { get; private set; }

        public ImmutableDictionary<int, AttributeCilFragment>? Replacements { get; private set; }

        public MethodInstanceModel? Resolve(CilInstruction instruction) => ((CilOperand.MethodInstance)instruction.Operand).Value;

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            Validated++;
            var empty = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty;
            return new(graph, empty, Unknown == Part.Stack ? empty : Calling(GetField).Stacks.ToImmutableDictionary());
        }

        ConstantLookup? IConstantLookupReader.Read(StackSlotProducers producers, int call, int slot, MemberLookupKind kind, ImmutableArray<LookupArgument> arguments)
        {
            Assert.Equal(MemberLookupKind.Field, kind);
            Assert.Equal([LookupArgument.Name], arguments);
            Asked = (call, slot, -1);
            return Unknown == Part.Arguments ? null : new(Read1, 2);
        }

        CliTypeIdentity? ILookupReceiverReader.Read(StackSlotProducers producers, int call, int slot)
        {
            Asked = Asked with { Receiver = slot };
            return Unknown == Part.Receiver ? null : Box;
        }

        public LookupAnswer Resolve(CliTypeIdentity runtimeType, MemberLookup lookup)
        {
            Assert.Equal((Box, Read1), (runtimeType, lookup));
            return Unknown == Part.Member ? LookupAnswer.Declined : new(Found, false);
        }

        public AttributeCilFragment Write(LookupMember? member)
        {
            Assert.Same(Found, member);
            return Answer;
        }

        public CilMethodBody Rewrite(CilMethodBody body, ImmutableDictionary<int, AttributeCilFragment> replacements)
        {
            Replacements = replacements;
            return Rewritten;
        }
    }
}
