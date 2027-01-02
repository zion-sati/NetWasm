// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// The report on a finished program: Main makes a Circle and calls Shape's Describe on it, Open is called from outside
// with any Shape, and nothing calls Dead, which makes a Circle and describes it too.
public sealed class ReceiverFlowAnalyzerTests
{
    private const CliValueKind Reference = CliValueKind.ManagedReference;
    private const CliValueKind Address = CliValueKind.ManagedAddress;
    private static readonly AssemblyIdentity Assembly = new("Flow");
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", Reference, isValueType: false);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4, isValueType: true);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity Program = CliTypeIdentity.Named(Assembly, "Test", "Program", false);
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(Assembly, "Test", "Shape", false);
    private static readonly CliTypeIdentity Circle = CliTypeIdentity.Named(Assembly, "Test", "Circle", false);
    private static readonly CliTypeIdentity Square = CliTypeIdentity.Named(Assembly, "Test", "Square", false);
    private static readonly CliTypeIdentity Frame = CliTypeIdentity.Named(Assembly, "Test", "Frame", true);
    private static readonly CliTypeIdentity Second = CliTypeIdentity.Named(Assembly, "Test", "Second", true);
    private static readonly CliTypeIdentity Unsafe =
        CliTypeIdentity.Named(CoreLib, "System.Runtime.CompilerServices", "Unsafe", false);

    private static readonly MethodInstanceModel Main = Method(1, "Main", Program, isStatic: true, Void);
    private static readonly MethodInstanceModel Open = Method(2, "Open", Program, isStatic: true, Void, Shape);
    private static readonly MethodInstanceModel Dead = Method(3, "Dead", Program, isStatic: true, Void);
    private static readonly MethodInstanceModel Describe = Method(4, "Describe", Shape, isStatic: false, Object);
    private static readonly MethodInstanceModel CircleConstructor = Method(5, ".ctor", Circle, isStatic: false, Void);
    private static readonly MethodInstanceModel CircleDescribe = Method(6, "Describe", Circle, isStatic: false, Object);
    private static readonly MethodInstanceModel SquareDescribe = Method(7, "Describe", Square, isStatic: false, Object);

    private static readonly (CilOperation, CilOperand, CliValueKind[])[] MakesACircleAndDescribesIt =
    [
        (CilOperation.NewObject, new CilOperand.MethodInstance(CircleConstructor), []),
        (CilOperation.CallVirtual, new CilOperand.MethodInstance(Describe), [Reference]),
        (CilOperation.Pop, None, [Reference]),
        (CilOperation.Return, None, []),
    ];

    private static readonly (CilOperation, CilOperand, CliValueKind[])[] ReturnsNull =
        [(CilOperation.LoadNull, None, []), (CilOperation.Return, None, [Reference])];

    private static CilOperand None => new CilOperand.None();

    [Fact]
    public void ACallIsPreciseWhereTheFlowSeesEveryReceiverAndBoundedWhereItDoesNot()
    {
        var result = Analyzer().Analyze(Shapes(), ReachabilityRoots.Empty with { InvokedMethods = [Open.Definition.Key] });

        var report = result.Report;
        Assert.Equal((6, 5), (report.Methods, report.FlowReachedMethods));
        Assert.Equal([Dead.CanonicalName], report.UnreachedSample);
        // Both calls have two receivers and targets today; the flow gives Main's one of each.
        Assert.Equal(new ReceiverFlowSiteTotals(2, 1, 4, 3, 4, 3), report.ReachedOnly.Virtual);
        Assert.Equal(new ReceiverFlowBoundedSite(Key(Open, 1), Describe.CanonicalName,
            [$"{Shape.CanonicalName}: boundary method's parameter"]), Assert.Single(report.BoundedSites), Bounded);
        var (site, receivers) = Assert.Single(result.PreciseReceivers);
        Assert.Equal(Key(Main, 1), site);
        Assert.Equal([Circle], receivers);
        Assert.True(report.Nodes > 0 && report.Edges > 0);
        Assert.InRange(report.ReachedOnlyMilliseconds, 0, report.Milliseconds);
        Assert.Empty(report.GenericVirtualSites);
        Assert.Empty(report.ReinterpretationWarnings);
        Assert.Empty(report.ViewedLayouts);
    }

    // With every method the closure kept reached, Dead's call counts too, and is as precise as Main's. The precise
    // receivers and the unreached methods are those before that.
    [Fact]
    public void ReachingEveryMethodCountsTheCallsOfThoseTheFlowDidNotReach()
    {
        var result = Analyzer().Analyze(Shapes(), ReachabilityRoots.Empty with { InvokedMethods = [Open.Definition.Key] });

        Assert.Equal(new ReceiverFlowSiteTotals(3, 2, 6, 4, 6, 4), result.Report.Everything.Virtual);
        Assert.DoesNotContain(Key(Dead, 1), result.PreciseReceivers.Keys);
    }

    // Unsafe.As over an address views each struct it names, except between a struct and data: that view counts only
    // where a call site uses the address, and this one drops it.
    [Fact]
    public void OnlyAViewBetweenAStructAndDataIsLeftToItsCallSites()
    {
        Assert.Equal([$"{Frame.CanonicalName}: As of {As(Second).CanonicalName}"], ViewsOf(As(Second)));
        Assert.Empty(ViewsOf(As(Byte)));

        static ImmutableArray<string> ViewsOf(MethodInstanceModel callee) => Analyzer().Analyze(Finished(Body(Main, [Frame],
            (CilOperation.LoadLocalAddress, new CilOperand.Index(0), []),
            (CilOperation.Call, new CilOperand.MethodInstance(callee), [Address]),
            (CilOperation.Pop, None, [Address]),
            (CilOperation.Return, None, []))), ReachabilityRoots.Empty).Report.ViewedLayouts;

        static MethodInstanceModel As(CliTypeIdentity to)
        {
            var signature = new MethodSignatureModel(CliTypeIdentity.ManagedByReference(to), [CliTypeIdentity.ManagedByReference(Frame)]);
            return new(new(new(CoreLib, 0x06000001), new(CoreLib, 0x02000001), "As", true, signature, 1), Unsafe,
                [Frame, to], signature);
        }
    }

    [Fact]
    public void RejectsMissingServicesAndArguments()
    {
        Assert.Throws<ArgumentNullException>("services", () => new ReceiverFlowAnalyzer(null!));
        Assert.Throws<ArgumentNullException>("program", () => Analyzer().Analyze(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>("roots", () => Analyzer().Analyze(Shapes(), null!));
    }

    private static bool Bounded(ReceiverFlowBoundedSite expected, ReceiverFlowBoundedSite actual) =>
        (expected.Site, expected.Declaration) == (actual.Site, actual.Declaration) && expected.Bounds.SequenceEqual(actual.Bounds);

    private static ReachableProgram Shapes() => Finished(
        Body(Main, [], MakesACircleAndDescribesIt),
        Body(Open, [],
            (CilOperation.LoadArgument, new CilOperand.Index(0), []),
            (CilOperation.CallVirtual, new CilOperand.MethodInstance(Describe), [Reference]),
            (CilOperation.Pop, None, [Reference]),
            (CilOperation.Return, None, [])),
        Body(Dead, [], MakesACircleAndDescribesIt),
        Body(CircleConstructor, [], (CilOperation.Return, None, [])),
        Body(CircleDescribe, [], ReturnsNull),
        Body(SquareDescribe, [], ReturnsNull));

    // Main is the entry point, and each virtual call has both shapes' targets.
    private static ReachableProgram Finished(params ManagedMethodBody[] bodies) => ValidationTestData.Program() with
    {
        EntryPoint = Main.Definition,
        Methods = bodies.ToImmutableDictionary(body => body.Method.Definition.Key).ToProgramDictionary(),
        DispatchCallSites = bodies.SelectMany(body => body.Body.Instructions
                .Where(instruction => instruction.Operation == CilOperation.CallVirtual)
                .Select(instruction => new DispatchCallSiteModel(body.Method.CanonicalName, instruction.Offset, Describe,
                    [new(Circle, CircleDescribe), new(Square, SquareDescribe)])))
            .ToImmutableDictionary(site => site.Key).ToProgramDictionary(),
    };

    private static ManagedMethodBody Body(MethodInstanceModel method, CliTypeIdentity[] locals,
        params (CilOperation Operation, CilOperand Operand, CliValueKind[] Entry)[] code)
    {
        var body = new CilMethodBody(method.Definition, 2, [.. locals.Select(local => local.StackKind)],
            [.. code.Select((item, offset) => new CilInstruction(offset, offset + 1, item.Operation, item.Operand))])
        {
            MethodInstance = method,
            LocalSignatureTypes = [.. locals],
        };
        var entries = code.Select((item, offset) => (item, offset))
            .ToImmutableDictionary(entry => entry.offset, entry => entry.item.Entry.ToImmutableArray());
        return new(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body), entries, entries));
    }

    private static MethodInstanceModel Method(int token, string name, CliTypeIdentity declaring, bool isStatic,
        CliTypeIdentity returns, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(returns, [.. parameters]);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), name, isStatic, signature, 1), declaring, [], signature);
    }

    private static string Key(MethodInstanceModel caller, int offset) => $"{caller.CanonicalName}@{offset:x8}";

    private static ReceiverFlowAnalyzer Analyzer()
    {
        var hierarchy = new Hierarchy();
        var fixtures = new Fixtures();
        return new(new ReceiverFlowServices(
            new ReceiverFlowBatchSummarizerFactory(new ReceiverFlowSummarizerFactory(fixtures, fixtures, ValidationTestData.Fields(),
                new NoDelegates(), new SiteKeys(), new NoRuntimeFields(), new NoReflectionObjects(), fixtures, new NoInlineArrays(), new NoPlacedReferences())),
            new AddressCallClassifier(), new NoDelegates(), hierarchy, hierarchy, new NoIntrinsics(), new TypeNumbering(), new RetypedReferences(),
            new FrameFields(), new NoBaseTypes(), new ReceiverFlowArgumentTypeReader(new ArgumentTypeReader())));
    }

    private sealed class NoPlacedReferences : IPlacedReferenceReader
    {
        public ImmutableArray<SharedReferenceAddress> Read(CliTypeIdentity type) => [];
    }

    // Circle and Square are Shapes.
    private sealed class Hierarchy : ITypeRelationshipClassifier, ITypeRelationshipKeyResolver
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(target == Shape && (candidate == Circle || candidate == Square)
                ? TypeRelationshipCharacteristics.Hierarchy
                : TypeRelationshipCharacteristics.None);

        public TypeRelationshipKeys Resolve(CliTypeIdentity type) => new(type.CanonicalName, FrozenSet<string>.Empty, Unbounded: true);
    }

    // The bodies' operands name their callees and types.
    private sealed class Fixtures : ICalledMethodResolver, ITypeOperandResolver, ITypeIdentityResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;

        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) =>
            throw new InvalidOperationException("No body names a type.");

        public CliTypeIdentity GetTypeIdentity(EntityKey type) => throw new InvalidOperationException("No type is resolved.");
    }

    private sealed class SiteKeys : IDispatchSiteKeyBuilder
    {
        public string Build(string caller, int offset) => $"{caller}@{offset:x8}";
    }

    private sealed class NoDelegates : IDelegateTypeRecognizer
    {
        public bool Recognize(CliTypeIdentity type) => false;
    }

    private sealed class NoRuntimeFields : IRuntimeWrittenFields
    {
        public bool IsWritten(FieldDefinitionModel field) => false;
    }

    private sealed class NoReflectionObjects : IReflectionObjectBounds
    {
        public CliTypeIdentity? Of(CilOperation operation) => null;
    }

    private sealed class NoInlineArrays : IReceiverFlowInlineArrays
    {
        public FlowNodeKey? ElementField(CliTypeIdentity array, CliTypeIdentity element) => null;
    }

    private sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }

    private sealed class NoBaseTypes : IReceiverFlowBaseTypes
    {
        public ImmutableArray<CliTypeIdentity> BaseTypes(CliTypeIdentity type) => [];
    }

    // Frame holds one object; Second holds no reference.
    private sealed class FrameFields : IReceiverFlowFieldLayouts
    {
        public ImmutableArray<(FlowNodeKey Node, CliTypeIdentity Type)> ReferenceFields(CliTypeIdentity type, bool statics = false) =>
            type == Frame && !statics ? [(new FlowNodeKey(FlowNodeKind.Field, "Frame.Value"), Object)] : [];
    }
}
