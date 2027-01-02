// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Contradictions;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class ConstantArgumentProgramReducerTests
{
    private readonly ThrowingContradictions _contradictions = new();

    [Fact]
    public void RejectsMissingInputsAndContradictoryIncomingSignatures()
    {
        var body = Managed();
        var calls = new FixedArguments([new(body.Method, []), new(body.Method, [new ScalarConstant.Int32(1)])]);
        var rewrites = new RecordingRewrites();
        Assert.Throws<ArgumentNullException>(() => ConstantArgumentProgramReducerFactory.Create(null!, new NoReturns(), rewrites, new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        Assert.Throws<ArgumentNullException>(() => ConstantArgumentProgramReducerFactory.Create(calls, null!, rewrites, new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        Assert.Throws<ArgumentNullException>(() => ConstantArgumentProgramReducerFactory.Create(calls, new NoReturns(), null!, new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        Assert.Throws<ArgumentNullException>(() => ConstantArgumentProgramReducerFactory.Create(calls, new NoReturns(), rewrites, null!, new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        Assert.Throws<ArgumentNullException>(() => ConstantArgumentProgramReducerFactory.Create(calls, new NoReturns(), rewrites, new GraphAnalyzer(), null!, new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        Assert.Throws<ArgumentNullException>(() => ConstantArgumentProgramReducerFactory.Create(calls, new NoReturns(), rewrites, new GraphAnalyzer(), new MethodFacts(), null!, new NoFields(), _contradictions, new()));
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(calls, new NoReturns(), rewrites, new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(Program(body), null!));
        Assert.Throws<InvalidOperationException>(() => reducer.Reduce(Program(body), ReachabilityRoots.Empty));
        Assert.Null(rewrites.Body);
    }

    [Theory]
    [InlineData(CliValueKind.ManagedReference, true)]
    [InlineData(CliValueKind.I4, false)]
    [InlineData(CliValueKind.NativeInt, false)]
    public void RewritesNullOnlyForReferenceParameters(CliValueKind kind, bool changes)
    {
        var original = Managed();
        var signature = MethodSignatureModel.Create(kind, kind);
        var method = original.Method with { Signature = signature, Definition = original.Method.Definition with { Signature = signature } };
        var body = original.Body with { Method = method.Definition, MethodInstance = method };
        var managed = new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var rewrites = new RecordingRewrites();
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(new FixedArguments([new(method, [new ScalarConstant.Null()])]), new NoReturns(), rewrites, new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        var result = reducer.Reduce(Program(managed), ReachabilityRoots.Empty);

        if (changes)
            Assert.Equal(CilOperation.LoadNull, Assert.Single(result).Value.Instructions[0].Operation);
        else
        {
            Assert.Empty(result);
            Assert.Null(rewrites.Body);
        }
    }

    // A test against null of a parameter no caller passes null is decided, unless a branch enters it in the middle, and
    // every parameter no caller passes null is recorded as non-null for the proofs, tested or not, along with what the
    // body recorded before.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecordsTheParametersNoCallerPassesNull(bool enteredInTheMiddle)
    {
        var original = Managed();
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference);
        var method = original.Method with { Signature = signature, Definition = original.Method.Definition with { Signature = signature } };
        // ldarg.0; brfalse 6; ldarg.1; pop; [ldarg.0; br 1 | nop; nop]; ldc.i4.1; ret
        var body = original.Body with
        {
            Method = method.Definition,
            MethodInstance = method,
            Instructions =
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)),
                Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(1)),
                Instruction(3, CilOperation.Pop),
                enteredInTheMiddle ? Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(0)) : Instruction(4, CilOperation.Nop),
                enteredInTheMiddle ? Instruction(5, CilOperation.Branch, new CilOperand.BranchTarget(1)) : Instruction(5, CilOperation.Nop),
                Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                Instruction(7, CilOperation.Return),
            ],
            NonNullArguments = [5],
        };
        var managed = new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(
            new FixedArguments([new(method, [new ScalarConstant.NonNull(), new ScalarConstant.NonNull()])]), new NoReturns(),
            new RecordingRewrites(), new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        var result = reducer.Reduce(Program(managed), ReachabilityRoots.Empty).Single().Value;

        Assert.Equal([0, 1, 5], result.NonNullArguments.Order());
        Assert.Equal(enteredInTheMiddle ? CilOperation.LoadArgument : CilOperation.Nop, result.Instructions[0].Operation);
    }

    // A body that already records every parameter no caller passes null, and has nothing else to reduce, is left as it
    // is, so the reduction ends; a parameter a caller passes null, or something not known, is not recorded; nor is one
    // of the generic cycle cutoff's body, which only throws and which the next closure makes again.
    [Theory]
    [InlineData("recorded")]
    [InlineData("null")]
    [InlineData("unknown")]
    [InlineData("cut")]
    public void RecordsNoParameterACallerMayPassNull(string passed)
    {
        var original = Managed();
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedAddress);
        var method = original.Method with { Signature = signature, Definition = original.Method.Definition with { Signature = signature } };
        var body = original.Body with
        {
            Method = method.Definition,
            MethodInstance = method,
            Instructions =
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(1, CilOperation.Pop),
                Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                Instruction(3, CilOperation.Return),
            ],
            NonNullArguments = passed == "recorded" ? [0] : [],
            GenericRecursion = passed == "cut" ? new("M<List<List<int>>>", "aborted") : null,
        };
        var managed = new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        ScalarConstant? argument = passed switch
        {
            "recorded" or "cut" => new ScalarConstant.NonNull(),
            "null" => new ScalarConstant.Null(),
            _ => null,
        };
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(
            new FixedArguments([new(method, [argument])]), new NoReturns(),
            new RecordingRewrites(), new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        Assert.Empty(reducer.Reduce(Program(managed), ReachabilityRoots.Empty));
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(8, false)]
    [InlineData(null, false)]
    public void RequiresAgreementFromEveryIncomingCall(int? second, bool changes)
    {
        var body = Managed();
        var collector = new FixedArguments([
            new(body.Method, [new ScalarConstant.Int32(7)]),
            new(body.Method, [second is { } value ? new ScalarConstant.Int32(value) : null]),
        ]);
        var rewrites = new RecordingRewrites();
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(collector, new NoReturns(), rewrites, new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        var result = reducer.Reduce(Program(body), ReachabilityRoots.Empty);

        if (changes)
        {
            var rewritten = Assert.Single(result).Value;
            Assert.Equal(new CilOperand.ConstantI4(7), rewritten.Instructions[0].Operand);
            Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[0].Operation);
            Assert.Same(rewritten, rewrites.Body);
        }
        else
        {
            Assert.Empty(result);
            Assert.Null(rewrites.Body);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void PreservesExternallyCallableBoundaries(int boundary)
    {
        var body = Managed();
        var program = Program(body);
        var roots = ReachabilityRoots.Empty;
        switch (boundary)
        {
            case 0: roots = roots with { Methods = [body.Method.Definition.Key] }; break;
            case 1: program = program with { Exports = [new("entry", body.Method.Definition.Key)] }; break;
            case 2: program = program with { CallableMethods = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(body.Method.CanonicalName, body.Method) }; break;
            case 3: program = program with { NativeCallbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(body.Method.CanonicalName, body.Method) }; break;
            case 4: program = program with { MethodDescriptors = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(body.Method.CanonicalName, body.Method) }; break;
            case 5: program = program with { EntryPoint = body.Method.Definition }; break;
            case 6: roots = roots with { InvokedMethods = [body.Method.Definition.Key] }; break;
            case 7:
                var site = new DispatchCallSiteModel("caller", 0, body.Method, [new(body.Method.DeclaringType, body.Method)]);
                program = program with { DispatchCallSites = ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(site.Key, site).ToProgramDictionary() };
                break;
        }
        var rewrites = new RecordingRewrites();
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(new FixedArguments([new(body.Method, [new ScalarConstant.Int32(7)])]), new NoReturns(), rewrites, new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        Assert.Empty(reducer.Reduce(program, roots));
        Assert.Null(rewrites.Body);
    }

    // A known-argument copy is reached only by the direct calls that pass its values, so the boundaries its method's key
    // names (a root, an export, the entry point, a method invoked by reflection) are the method's, not the copy's.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(6)]
    public void ACopyOfABoundaryIsNoBoundary(int boundary)
    {
        var body = Managed(known: KnownArgumentSet.Of([new KnownArgument(0, KnownNull.Instance)]));
        var program = Program(body);
        var roots = ReachabilityRoots.Empty;
        switch (boundary)
        {
            case 0: roots = roots with { Methods = [body.Method.Definition.Key] }; break;
            case 1: program = program with { Exports = [new("entry", body.Method.Definition.Key)] }; break;
            case 5: program = program with { EntryPoint = body.Method.Definition }; break;
            default: roots = roots with { InvokedMethods = [body.Method.Definition.Key] }; break;
        }
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(new FixedArguments([new(body.Method, [new ScalarConstant.Int32(7)])]),
            new NoReturns(), new RecordingRewrites(), new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        Assert.Equal(new CilOperand.ConstantI4(7), Assert.Single(reducer.Reduce(program, roots)).Value.Instructions[0].Operand);
    }

    // A virtual call's arguments reach the targets its dispatch site lists. A site the reducer cannot account for leaves
    // its targets open: one sharing the object dispatch body, one on object's own method, a call naming a site the
    // program does not list (its declaration's targets go open), a listed site no read body makes, and a target whose
    // parameters are not the declaration's.
    [Theory]
    [InlineData("listed", true)]
    [InlineData("shared", false)]
    [InlineData("object", false)]
    [InlineData("unlisted", false)]
    [InlineData("unread", false)]
    [InlineData("other parameters", false)]
    public void DispatchedCallsReachTheTargetsTheirSiteLists(string shape, bool changes)
    {
        var body = Managed();
        var declaration = Method(9) with { Signature = body.Method.Signature };
        declaration = declaration with { Definition = declaration.Definition with { Signature = body.Method.Signature } };
        if (shape == "object")
            declaration = declaration with { DeclaringType = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false) };
        // A delegate's closed target takes a parameter its Invoke does not declare.
        if (shape == "other parameters") declaration = Method(9);
        var site = new DispatchCallSiteModel("caller", 0, declaration, [new(body.Method.DeclaringType, body.Method)])
        {
            SharesObjectDispatch = shape == "shared",
        };
        var sites = ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(site.Key, site);
        if (shape == "unread")
        {
            var other = site with { Caller = "other" };
            sites = sites.Add(other.Key, other);
        }
        var call = new ConstantCallEvaluation(declaration, [new ScalarConstant.Int32(7)])
        {
            DispatchSite = shape == "unlisted" ? "elsewhere@00000000" : site.Key,
        };
        var rewrites = new RecordingRewrites();
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(new FixedArguments([call]), new NoReturns(), rewrites, new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        var result = reducer.Reduce(Program(body) with { DispatchCallSites = sites.ToProgramDictionary() }, ReachabilityRoots.Empty);

        if (changes)
            Assert.Equal(new CilOperand.ConstantI4(7), Assert.Single(result).Value.Instructions[0].Operand);
        else
            Assert.Empty(result);
    }

    // Sites that share their targets array (sites of one slot use with one bound do) each pass the targets their own
    // arguments: the array's targets are found once, and every call still counts.
    [Theory]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void SitesSharingATargetsArrayEachPassTheirArguments(int second, bool changes)
    {
        var body = Managed();
        var declaration = Method(9) with { Signature = body.Method.Signature };
        declaration = declaration with { Definition = declaration.Definition with { Signature = body.Method.Signature } };
        ImmutableArray<DispatchTargetModel> targets = [new(body.Method.DeclaringType, body.Method)];
        var first = new DispatchCallSiteModel("caller", 0, declaration, targets);
        var other = new DispatchCallSiteModel("caller", 4, declaration, targets);
        var sites = ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(first.Key, first).Add(other.Key, other);
        ImmutableArray<ConstantCallEvaluation> calls =
        [
            new(declaration, [new ScalarConstant.Int32(7)]) { DispatchSite = first.Key },
            new(declaration, [new ScalarConstant.Int32(second)]) { DispatchSite = other.Key },
        ];
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(new FixedArguments(calls), new NoReturns(), new RecordingRewrites(), new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        var result = reducer.Reduce(Program(body) with { DispatchCallSites = sites.ToProgramDictionary() }, ReachabilityRoots.Empty);

        if (changes)
            Assert.Equal(new CilOperand.ConstantI4(7), Assert.Single(result).Value.Instructions[0].Operand);
        else
            Assert.Empty(result);
    }

    // A span parameter every caller passes at one length answers a Length read with it and IsEmpty with whether it is 0;
    // the ldarga before the read becomes a nop. Two lengths, or an unknown argument, change nothing.
    [Theory]
    [InlineData("get_Length", 0, 0, 0)]
    [InlineData("get_IsEmpty", 0, 0, 1)]
    [InlineData("get_Length", 3, 3, 3)]
    [InlineData("get_IsEmpty", 3, 3, 0)]
    [InlineData("get_Length", 3, 4, null)]
    [InlineData("get_Length", 3, null, null)]
    public void ASpanParameterOfOneLengthAnswersItsLengthReads(string property, int first, int? second, int? value)
    {
        var span = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "ReadOnlySpan`1", true),
            [CliTypeIdentity.Primitive("char", CliValueKind.I4)]);
        var read = Method(5) with { DeclaringType = span };
        read = read with { Definition = read.Definition with { Name = property } };
        var original = Managed();
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ValueType);
        var method = original.Method with { Signature = signature, Definition = original.Method.Definition with { Signature = signature } };
        var body = original.Body with
        {
            Method = method.Definition,
            MethodInstance = method,
            Instructions =
            [
                Instruction(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
                Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(read)),
                Instruction(2, CilOperation.Return),
            ],
        };
        var managed = new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(
            new FixedArguments([new(method, [new ScalarConstant.SpanLength(first)]), new(method, [second is { } other ? new ScalarConstant.SpanLength(other) : null])]), new NoReturns(), new RecordingRewrites(),
            new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        var result = reducer.Reduce(Program(managed), ReachabilityRoots.Empty);

        if (value is not { } answered)
        {
            Assert.Empty(result);
            return;
        }
        var instructions = Assert.Single(result).Value.Instructions;
        Assert.Equal(CilOperation.Nop, instructions[0].Operation);
        Assert.Equal(new CilOperand.ConstantI4(answered), instructions[1].Operand);
    }

    // The body stores another span to the parameter before it reads the length, so the callers' length is not the one read.
    [Fact]
    public void AStoredSpanParameterKeepsItsLengthReads()
    {
        var span = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "ReadOnlySpan`1", true),
            [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
        var read = Method(5) with { DeclaringType = span };
        read = read with { Definition = read.Definition with { Name = "get_Length" } };
        var original = Managed();
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ValueType, CliValueKind.ValueType);
        var method = original.Method with { Signature = signature, Definition = original.Method.Definition with { Signature = signature } };
        var body = original.Body with
        {
            Method = method.Definition,
            MethodInstance = method,
            Instructions =
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
                Instruction(1, CilOperation.StoreArgument, new CilOperand.Index(0)),
                Instruction(2, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
                Instruction(3, CilOperation.Call, new CilOperand.MethodInstance(read)),
                Instruction(4, CilOperation.Return),
            ],
        };
        var managed = new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(
            new FixedArguments([new(method, [new ScalarConstant.SpanLength(3), null])]), new NoReturns(), new RecordingRewrites(),
            new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        Assert.Empty(reducer.Reduce(Program(managed), ReachabilityRoots.Empty));
    }

    [Theory]
    [InlineData(CilOperation.LoadArgumentAddress)]
    [InlineData(CilOperation.StoreArgument)]
    public void PreservesAliasedOrMutatedArguments(CilOperation hazard)
    {
        var original = Managed();
        var body = original.Body with
        {
            Instructions = hazard == CilOperation.StoreArgument
                ? [Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
                    Instruction(1, hazard, new CilOperand.Index(0)),
                    Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(0)), Instruction(3, CilOperation.Return)]
                : [Instruction(0, hazard, new CilOperand.Index(0)), Instruction(1, CilOperation.Pop),
                    Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(0)), Instruction(3, CilOperation.Return)],
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var method = new ManagedMethodBody(original.Method, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(new FixedArguments([new(method.Method, [new ScalarConstant.Int32(7)])]), new NoReturns(), new RecordingRewrites(), new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        Assert.Empty(reducer.Reduce(Program(method), ReachabilityRoots.Empty));
    }

    // A parameter the method stores to holds its callers' constant until the store: the load only the method's start
    // reaches reads the constant, and the one a store may reach keeps the parameter. Callers that pass two values, or a
    // body too large to follow its stores, leave every load.
    [Theory]
    [InlineData("one value", true)]
    [InlineData("two values", false)]
    [InlineData("too large", false)]
    public void AStoredParametersLoadsBeforeItsStoresReadTheConstant(string shape, bool changes)
    {
        var original = Managed();
        // ldarg.0; brfalse 4; ldc.i4 2; starg 0; ldarg.0; ret
        var body = original.Body with
        {
            Instructions =
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
                Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
                Instruction(3, CilOperation.StoreArgument, new CilOperand.Index(0)),
                Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(5, CilOperation.Return),
            ],
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var method = new ManagedMethodBody(original.Method, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        ImmutableArray<ConstantCallEvaluation> calls = shape == "two values"
            ? [new(method.Method, [new ScalarConstant.Int32(7)]), new(method.Method, [new ScalarConstant.Int32(8)])]
            : [new(method.Method, [new ScalarConstant.Int32(7)])];
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(new FixedArguments(calls), new NoReturns(), new RecordingRewrites(),
            new GraphAnalyzer(), new MethodFacts(), shape == "too large" ? new UnfollowedStores() : new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        var result = reducer.Reduce(Program(method), ReachabilityRoots.Empty);

        if (!changes)
        {
            Assert.Empty(result);
            return;
        }
        var instructions = Assert.Single(result).Value.Instructions;
        Assert.Equal((CilOperation.LoadInt32, (CilOperand)new CilOperand.ConstantI4(7)), (instructions[0].Operation, instructions[0].Operand));
        Assert.Equal((CilOperation.LoadArgument, (CilOperand)new CilOperand.Index(0)), (instructions[4].Operation, instructions[4].Operand));
    }

    // A rewrite that makes a caller pass a constant specializes the callee in the same reduction: the caller's rewritten
    // body is analyzed again and its calls collected again, without another closure.
    [Fact]
    public void ACalleeTheRewriteMakesConstantChangesInTheSameReduction()
    {
        var outer = Managed(1);
        var caller = Managed(2);
        var callee = Managed(3);
        Assert.NotEqual(caller.Method.CanonicalName, callee.Method.CanonicalName);
        // The outer method passes 7 to the caller, which passes its own argument to the callee: unknown until the
        // caller's load of it becomes the constant.
        var seen = new List<(ManagedMethodBody Body, NonNullCalls NonNull)>();
        var collector = new BodyArguments(body =>
            body.Method == outer.Method ? [new(caller.Method, [new ScalarConstant.Int32(7)])]
            : body.Method == caller.Method
                ? [new(callee.Method, [body.Body.Instructions[0].Operation == CilOperation.LoadInt32 ? new ScalarConstant.Int32(7) : null])]
                : [], seen);
        var analyzer = new GraphAnalyzer();
        // What the finder found names a dispatch site, which a rewritten body's offsets may no longer match.
        var found = new NonNullCalls(ImmutableHashSet<string>.Empty, ImmutableDictionary<string, DispatchCallSiteModel>.Empty
            .Add("site", new DispatchCallSiteModel(outer.Method.CanonicalName, 0, callee.Method, [])));
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(collector, new KnownReturns(found), new RecordingRewrites(), analyzer,
            new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        var program = Program(outer) with
        {
            Methods = Program(outer).Methods.Add(caller.Method.Definition.Key, caller).Add(callee.Method.Definition.Key, callee),
        };

        var result = reducer.Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal([caller.Method.CanonicalName, callee.Method.CanonicalName], result.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(CilOperation.LoadInt32, result[callee.Method.CanonicalName].Instructions[0].Operation);
        Assert.Equal(2, analyzer.Analyzed);
        Assert.All(seen.Take(3), collected => Assert.Same(found, collected.NonNull));
        Assert.Equal(5, seen.Count);
        Assert.All(seen.Skip(3), collected => Assert.Empty(collected.NonNull.Sites));
        Assert.All(seen.Skip(3), collected => Assert.Same(found.Methods, collected.NonNull.Methods));
    }

    // A method a body inlined is called there in effect, with what the body passed, and no call is left to read; a later
    // round may make the call again. Specialized on the calls that remain, its body would be wrong for that one, so it is
    // left open, as a method called from outside IL is.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AMethodABodyInlinedStaysOpen(bool inlined, bool changes)
    {
        var callee = Managed(1);
        var caller = Managed(2);
        if (inlined) caller = WithInlined(caller, callee.Method.CanonicalName);
        var collector = new BodyArguments(body =>
            body.Method == caller.Method ? [new(callee.Method, [new ScalarConstant.Int32(7)])] : []);
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(collector, new NoReturns(), new RecordingRewrites(),
            new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        var program = Program(callee) with { Methods = Program(callee).Methods.Add(caller.Method.Definition.Key, caller) };

        var result = reducer.Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal(changes, result.ContainsKey(callee.Method.CanonicalName));
    }

    // A rewritten body's optimizer may inline a method the body called: that method is open from then on, in the same
    // reduction.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMethodARewrittenBodyInlinesStaysOpen(bool inlines)
    {
        var outer = Managed(1);
        var caller = Managed(2);
        var callee = Managed(3);
        var collector = new BodyArguments(body =>
            body.Method == outer.Method ? [new(caller.Method, [new ScalarConstant.Int32(7)])]
            : body.Method == caller.Method
                ? [new(callee.Method, [body.Body.Instructions[0].Operation == CilOperation.LoadInt32 ? new ScalarConstant.Int32(7) : null])]
                : []);
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(collector, new NoReturns(), new RecordingRewrites(),
            new GraphAnalyzer(inlines ? callee.Method.CanonicalName : null), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        var program = Program(outer) with
        {
            Methods = Program(outer).Methods.Add(caller.Method.Definition.Key, caller).Add(callee.Method.Definition.Key, callee),
        };

        var result = reducer.Reduce(program, ReachabilityRoots.Empty);

        Assert.True(result.ContainsKey(caller.Method.CanonicalName));
        Assert.Equal(!inlines, result.ContainsKey(callee.Method.CanonicalName));
    }

    // A call passing a value no specialization of its callee saw is one the reducer missed when it specialized: the body
    // reads the wrong value, so the compile fails. A value not known proves nothing, as a rewritten caller's call can be
    // read with less than it was before.
    [Theory]
    [InlineData(7, false)]
    [InlineData(null, false)]
    [InlineData(8, true)]
    public void ACallNoSpecializationSawFailsTheCompile(int? later, bool fails)
    {
        var callee = Managed(1);
        var caller = Managed(2);
        int? passed = 7;
        var collector = new BodyArguments(body => body.Method == caller.Method
            ? [new(callee.Method, [passed is { } value ? new ScalarConstant.Int32(value) : null])]
            : []);
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(collector, new NoReturns(), new RecordingRewrites(),
            new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        var program = Program(callee) with { Methods = Program(callee).Methods.Add(caller.Method.Definition.Key, caller) };
        Assert.True(reducer.Reduce(program, ReachabilityRoots.Empty).ContainsKey(callee.Method.CanonicalName));

        passed = later;
        var round = () => reducer.Reduce(program, ReachabilityRoots.Empty);

        if (fails)
        {
            var failure = Assert.Throws<InvalidOperationException>(round);
            Assert.Contains($"'{callee.Method.CanonicalName}' on parameter 0 being one of [{new ScalarConstant.Int32(7)}]", failure.Message);
            Assert.EndsWith($"passes {new ScalarConstant.Int32(8)}: '{caller.Method.CanonicalName}' passes it.", failure.Message);
        }
        else
        {
            round();
        }
    }

    // What a specialization makes of a method can be a call that passes another it specialized a value it did not see. The
    // round after tells of it, though the argument can no longer be read, unless the call is gone.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACallASpecializationMadeFailsTheNextRoundUnlessItIsGone(bool stays)
    {
        var callee = Managed(1);
        var caller = Managed(2);
        var rewritten = Managed(3);
        var first = true;
        var collector = new BodyArguments(body =>
            body.Method == caller.Method
                ? [new(callee.Method, [new ScalarConstant.Int32(7)]), new(rewritten.Method, [new ScalarConstant.Int32(5)])]
            : body.Method != rewritten.Method ? []
            : first ? ReferenceEquals(body, rewritten) ? [] : [new(callee.Method, [new ScalarConstant.Int32(8)])]
            : stays ? [new(callee.Method, [null])] : []);
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(collector, new NoReturns(), new RecordingRewrites(),
            new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        var program = Program(callee) with
        {
            Methods = Program(callee).Methods.Add(caller.Method.Definition.Key, caller).Add(rewritten.Method.Definition.Key, rewritten),
        };
        Assert.Equal(2, reducer.Reduce(program, ReachabilityRoots.Empty).Count);

        first = false;
        var round = Record.Exception(() => reducer.Reduce(program, ReachabilityRoots.Empty));

        if (stays) Assert.EndsWith($"'{rewritten.Method.CanonicalName}' passes it.", Assert.IsType<InvalidOperationException>(round).Message);
        else Assert.Null(round);
    }

    // The failure names where the value comes from: a caller that passes it, and a caller that passes on its own
    // parameter, followed a few callers up. The forwarder's own caller passes 7, not the 8, and the chain through f4 is
    // cut after three callers.
    [Fact]
    public void AMissedCallsFailureFollowsForwardedParametersAFewCallersUp()
    {
        var outer = Managed(1);
        ManagedMethodBody[] chain = [Managed(2), Managed(3), Managed(4), Managed(5)];
        var forwarder = Managed(6);
        var direct = Managed(7);
        var callee = Managed(8);
        var passes = false;
        var collector = new BodyArguments(body =>
            body.Method == outer.Method
                ? [new(chain[0].Method, [new ScalarConstant.Int32(7)]), new(forwarder.Method, [new ScalarConstant.Int32(7)])]
            : body.Method == forwarder.Method || body.Method == chain[^1].Method ? Forward(callee)
            : Array.FindIndex(chain, link => link.Method == body.Method) is var link && link >= 0 ? Forward(chain[link + 1])
            : body.Method == direct.Method && passes ? [new(callee.Method, [new ScalarConstant.Int32(8)])]
            : []);
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(collector, new NoReturns(), new RecordingRewrites(),
            new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        var program = Program(outer) with
        {
            Methods = new[] { forwarder, direct, callee }.Concat(chain)
                .Aggregate(Program(outer).Methods, static (methods, body) => methods.Add(body.Method.Definition.Key, body)),
        };
        Assert.True(reducer.Reduce(program, ReachabilityRoots.Empty).ContainsKey(callee.Method.CanonicalName));

        passes = true;
        var failure = Assert.Throws<InvalidOperationException>(() => reducer.Reduce(program, ReachabilityRoots.Empty));

        Assert.Contains($"{Name(direct)} passes it", failure.Message);
        Assert.Contains($"{Name(forwarder)} passes on its parameter 0 (no body's call passes it)", failure.Message);
        Assert.Contains($"{Name(chain[3])} passes on its parameter 0 ({Name(chain[2])} passes on its parameter 0 " +
            $"({Name(chain[1])} passes on its parameter 0 ({Name(chain[0])} passes on its parameter 0)))", failure.Message);

        static ImmutableArray<ConstantCallEvaluation> Forward(ManagedMethodBody to) =>
            [new(to.Method, [null]) { ForwardedParameters = [0] }];
        static string Name(ManagedMethodBody body) => $"'{body.Method.CanonicalName}'";
    }

    // A method specialized again keeps relying on the value an earlier specialization took for a parameter the later one
    // leaves alone: its body may still hold that value, so a call passing another fails the compile.
    [Fact]
    public void ALaterSpecializationKeepsWhatAnEarlierOneReliedOn()
    {
        var callee = TwoParameters(1);
        var caller = Managed(2);
        ScalarConstant?[] passed = [new ScalarConstant.Int32(7), null];
        var collector = new BodyArguments(body => body.Method == caller.Method ? [new(callee.Method, [.. passed])] : []);
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(collector, new NoReturns(), new RecordingRewrites(),
            new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        var program = Program(callee) with { Methods = Program(callee).Methods.Add(caller.Method.Definition.Key, caller) };
        Assert.True(reducer.Reduce(program, ReachabilityRoots.Empty).ContainsKey(callee.Method.CanonicalName));
        passed = [null, new ScalarConstant.Int32(5)];
        Assert.True(reducer.Reduce(program, ReachabilityRoots.Empty).ContainsKey(callee.Method.CanonicalName));

        passed = [new ScalarConstant.Int32(8), new ScalarConstant.Int32(5)];
        var failure = Assert.Throws<InvalidOperationException>(() => reducer.Reduce(program, ReachabilityRoots.Empty));

        Assert.Contains($"'{callee.Method.CanonicalName}' on parameter 0 being one of [{new ScalarConstant.Int32(7)}]",
            failure.Message);
    }

    // The chain may take a reduction's rewrite of one method and drop its rewrite of another (where an earlier
    // optimization also changed that one), so a later round must not rely on a call the reduction's own rewrite removed.
    // Here the caller passes on the 7 it is given to the switch, and once rewritten no longer makes that call: the switch
    // stays specialized for 0 and 7, so 7 can still reach its default, rather than for the 0 the other method passes
    // alone, which would make case 0 certain and send the dropped caller's 7 there. A rewritten body that copied in a
    // method may call the switch again from the copy (here passing 0), which hides the removal from a count of calls.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARoundReliesOnNoCallAnEarlierRewriteRemoved(bool copiesIn)
    {
        var outer = Managed(1);
        var caller = Managed(2);
        var callee = SwitchMethod(3);
        var other = Managed(4);
        var collector = new BodyArguments(body =>
            body.Method == outer.Method ? [new(caller.Method, [new ScalarConstant.Int32(7)])]
            : body.Method == other.Method ? [new(callee.Method, [new ScalarConstant.Int32(0)])]
            : body.Method != caller.Method ? []
            : body.Body.Instructions[0].Operation != CilOperation.LoadInt32 ? [new(callee.Method, [null]) { ForwardedParameters = [0] }]
            : copiesIn ? [new(callee.Method, [new ScalarConstant.Int32(0)])]
            : []);
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(collector, new NoReturns(), new RecordingRewrites(),
            new GraphAnalyzer(copiesIn ? "copied" : null), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));
        var program = Program(outer) with
        {
            Methods = Program(outer).Methods.Add(caller.Method.Definition.Key, caller).Add(callee.Method.Definition.Key, callee)
                .Add(other.Method.Definition.Key, other),
        };

        var result = reducer.Reduce(program, ReachabilityRoots.Empty);

        Assert.True(result.ContainsKey(caller.Method.CanonicalName));
        Assert.Equal([1, 2], Skipped(result[callee.Method.CanonicalName]));
        Assert.Empty(Certain(result[callee.Method.CanonicalName]));
    }

    // A switch on a parameter (as the reader lowers it, a test per case) whose callers pass only some of the case values
    // never takes the others' tests, so the cases only they reach (ThrowHelper.GetArgumentName's names a program never
    // passes) become unreachable: such a test's ldc.i4 becomes a pop and its bne.un a br to the next test. Where every
    // passed value has a test, the last of them cannot fail and the default after the chain becomes unreachable: its
    // ldc.i4 becomes a pop and its bne.un a nop. A value with no test can reach the default, so nothing is made certain.
    [Theory]
    [InlineData(new[] { 0, 2 }, new[] { 1 }, 2)]
    [InlineData(new[] { 1, 7 }, new[] { 0, 2 }, null)]
    [InlineData(new[] { 1 }, new[] { 0, 2 }, 1)]
    [InlineData(new[] { 0, 1, 2 }, new int[0], 2)]
    public void ASwitchKeepsOnlyTheTestsOfValuesItsCallersPass(int[] passed, int[] skipped, int? certain)
    {
        var method = SwitchMethod(3);
        var calls = passed.Select(value => new ConstantCallEvaluation(method.Method, [new ScalarConstant.Int32(value)]))
            .ToImmutableArray();
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(new FixedArguments(calls), new NoReturns(), new RecordingRewrites(), new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        var result = reducer.Reduce(Program(method), ReachabilityRoots.Empty);

        var body = Assert.Single(result).Value;
        Assert.Equal(skipped, Skipped(body));
        Assert.Equal(certain is { } value ? [value] : [], Certain(body));
    }

    // A caller that passes on its own parameter passes what its callers pass for it; a caller called other than directly
    // (here a delegate's target) may receive anything, so nothing is pruned for it, and past MaximumValues neither. A
    // test that a branch from elsewhere also enters may see another value, so the chain stops before it.
    [Theory]
    [InlineData(false, 2, false, new[] { 0 })]
    [InlineData(false, 1, false, new[] { 0, 2 })]
    [InlineData(true, 2, false, null)]
    [InlineData(false, ParameterInputSolver.MaximumValues + 1, false, null)]
    [InlineData(false, 2, true, null)]
    public void AForwardedParameterCarriesItsCallersValues(bool openCaller, int values, bool enteredFromElsewhere, int[]? skipped)
    {
        var outer = Managed(1);
        var caller = Managed(2);
        var callee = SwitchMethod(3, enteredFromElsewhere);
        var collector = new BodyArguments(body =>
            body.Method == outer.Method
                ? [.. Enumerable.Range(1, values).Select(value =>
                    new ConstantCallEvaluation(caller.Method, [new ScalarConstant.Int32(value)]))]
                : body.Method == caller.Method
                    ? [new(callee.Method, [null]) { ForwardedParameters = [0] }]
                    : []);
        var program = Program(outer) with
        {
            Methods = Program(outer).Methods.Add(caller.Method.Definition.Key, caller).Add(callee.Method.Definition.Key, callee),
        };
        if (openCaller)
        {
            program = program with
            {
                CallableMethods = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(caller.Method.CanonicalName, caller.Method),
            };
        }
        var reducer = AsReducer(ConstantArgumentProgramReducerFactory.Create(collector, new NoReturns(), new RecordingRewrites(), new GraphAnalyzer(), new MethodFacts(), new ReachingStores(StoredSlots.Arguments), new NoFields(), _contradictions, new()));

        var result = reducer.Reduce(program, ReachabilityRoots.Empty);

        if (skipped is null)
        {
            Assert.False(result.ContainsKey(callee.Method.CanonicalName));
            return;
        }
        Assert.Equal(skipped, Skipped(result[callee.Method.CanonicalName]));
    }

    // M(int p) => p switch { 0 => 10, 1 => 11, 2 => 12, _ => -1 }, as the reader lowers it: 0 ldarg.0; then a test per
    // case at 1, 6 and 11 (dup; ldc.i4 i; bne.un next; pop; br case); 16 pop; 17 the default; the cases at 19, 21, 23.
    // Entered from elsewhere, a branch at the end also goes to the first test.
    private static ManagedMethodBody SwitchMethod(int token, bool enteredFromElsewhere = false)
    {
        var original = Managed(token);
        var instructions = new List<CilInstruction> { Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)) };
        foreach (var (value, target) in new[] { (0, 19), (1, 21), (2, 23) })
        {
            var at = instructions.Count;
            instructions.Add(Instruction(at, CilOperation.Duplicate));
            instructions.Add(Instruction(at + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)));
            instructions.Add(Instruction(at + 2, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(at + 5)));
            instructions.Add(Instruction(at + 3, CilOperation.Pop));
            instructions.Add(Instruction(at + 4, CilOperation.Branch, new CilOperand.BranchTarget(target)));
        }
        instructions.Add(Instruction(16, CilOperation.Pop));
        instructions.Add(Instruction(17, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)));
        instructions.Add(Instruction(18, CilOperation.Return));
        foreach (var (at, value) in new[] { (19, 10), (21, 11), (23, 12) })
        {
            instructions.Add(Instruction(at, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)));
            instructions.Add(Instruction(at + 1, CilOperation.Return));
        }
        if (enteredFromElsewhere)
        {
            instructions.Add(Instruction(25, CilOperation.LoadArgument, new CilOperand.Index(0)));
            instructions.Add(Instruction(26, CilOperation.Branch, new CilOperand.BranchTarget(1)));
        }
        var body = original.Body with { MaxStack = 3, Instructions = [.. instructions] };
        return new(original.Method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    private static readonly int[] CaseValues = [0, 1, 2];

    // The case values whose tests a rewrite skips: their ldc.i4 became a pop.
    // The case values whose tests a rewrite made certain: their ldc.i4 became a pop and their bne.un a nop.
    private static int[] Certain(CilMethodBody body) =>
        [.. CaseValues.Where(value => body.Instructions[2 + value * 5].Operation == CilOperation.Pop &&
            body.Instructions[3 + value * 5].Operation == CilOperation.Nop)];

    private static int[] Skipped(CilMethodBody body) =>
        [.. CaseValues.Where(value => body.Instructions[2 + value * 5].Operation == CilOperation.Pop &&
            body.Instructions[3 + value * 5].Operation == CilOperation.Branch)];

    private static IReachableProgramReducer AsReducer(IReachableProgramReducer reducer) => reducer;

    internal static ManagedMethodBody Managed(int token = 1, KnownArgumentSet? known = null)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        var method = Method(token);
        method = method with { Definition = method.Definition with { Signature = signature }, Signature = signature, KnownArguments = known };
        var body = new CilMethodBody(method.Definition, 1, [],
            [Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)), Instruction(1, CilOperation.Return)])
        { MethodInstance = method };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new(method, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    // M(int a, int b) => a + b.
    private static ManagedMethodBody TwoParameters(int token)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.I4);
        var method = Method(token);
        method = method with { Definition = method.Definition with { Signature = signature }, Signature = signature };
        var body = new CilMethodBody(method.Definition, 2, [],
        [
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(2, CilOperation.Add),
            Instruction(3, CilOperation.Return),
        ])
        { MethodInstance = method };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new(method, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    private static ManagedMethodBody WithInlined(ManagedMethodBody body, string inlined)
    {
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body.Body with { InlinedMethods = [inlined] });
        return new(body.Method, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    internal static ReachableProgram Program(ManagedMethodBody body) => new(null,
        ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(body.Method.Definition.Key, body).ToProgramDictionary(),
        [], [], [], [], [], [], ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
        ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    // A body too large to follow its stores one at a time.
    private sealed class UnfollowedStores : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots) => null;
    }

    private sealed class FixedArguments(ImmutableArray<ConstantCallEvaluation> calls) : ICallArgumentConstantCollector
    {
        public ImmutableArray<ConstantCallEvaluation> Collect(ManagedMethodBody method, NonNullCalls nonNull) => calls;
    }

    private sealed class BodyArguments(Func<ManagedMethodBody, ImmutableArray<ConstantCallEvaluation>> calls,
        List<(ManagedMethodBody Body, NonNullCalls NonNull)>? seen = null) : ICallArgumentConstantCollector
    {
        public ImmutableArray<ConstantCallEvaluation> Collect(ManagedMethodBody method, NonNullCalls nonNull)
        {
            seen?.Add((method, nonNull));
            return calls(method);
        }
    }

    private sealed class KnownReturns(NonNullCalls found) : INonNullReturnFinder
    {
        public NonNullCalls Find(IReadOnlyList<ManagedMethodBody> bodies, IReadOnlyDictionary<string, DispatchCallSiteModel> sites) => found;
    }

    private sealed class NoReturns : INonNullReturnFinder
    {
        public NonNullCalls Find(IReadOnlyList<ManagedMethodBody> bodies, IReadOnlyDictionary<string, DispatchCallSiteModel> sites) =>
            NonNullCalls.None;
    }

    // Analyses a rewritten body as far as the reducer reads it: its control flow, and the method its optimizer inlines.
    private sealed class GraphAnalyzer(string? inlines = null) : IReachableMethodAnalyzer
    {
        public int Analyzed { get; private set; }

        public ReachableMethodAnalysis Analyze(ReachableMethodRequest request)
        {
            Analyzed++;
            var rewritten = inlines is null ? request.RewrittenBody! : request.RewrittenBody! with { InlinedMethods = [inlines] };
            var graph = new ControlFlowGraphBuilderFactory().Create().Build(rewritten);
            var body = new ManagedMethodBody(request.Method, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
                ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
            return new(request.Method, body, [], [], new([], [], [], [], [], [], [], [], [], [], []))
            {
                ReachableRegions = [],
            };
        }
    }

    private sealed class RecordingRewrites : IMethodSpecializer
    {
        public CilMethodBody? Body { get; private set; }
        public CilMethodBody Rewrite(CilMethodBody body) => Body = body;
    }

    private sealed class ThrowingContradictions : IProgramContradictionRecorder
    {
        public void Record(string contradiction) => throw new InvalidOperationException(contradiction);
    }
}
