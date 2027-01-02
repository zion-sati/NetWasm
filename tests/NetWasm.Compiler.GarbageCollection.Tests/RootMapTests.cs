// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using StructuredMethod = NetWasm.Compiler.ControlFlow.ManagedMethodBody;

namespace NetWasm.Compiler.GarbageCollection.Tests;

public sealed class RootMapTests
{
    private static readonly AssemblyIdentity Assembly = new("Roots");
    private static readonly EntityKey TypeKey = Key(0x02000001);
    private static readonly EntityKey EntryKey = Key(0x06000001);
    private static readonly EntityKey AllocatorKey = Key(0x06000002);
    private static readonly EntityKey ConstructorKey = Key(0x06000003);
    private static readonly EntityKey LeafKey = Key(0x06000004);
    private static readonly EntityKey ExternalKey = Key(0x06000005);
    private static readonly EntityKey StaticInitializerKey = Key(0x06000006);
    private static readonly EntityKey
      JSImportKey = Key(0x06000007);
    private static readonly EntityKey PairCallKey = Key(0x06000008);
    private static readonly EntityKey PairVirtualKey = Key(0x06000009);
    private static readonly EntityKey AddressCallKey = Key(0x0600000a);
    private static readonly EntityKey ReferenceVirtualKey = Key(0x0600000b);
    private static readonly EntityKey NativeKey = Key(0x0600000c);
    private static readonly EntityKey StaticFieldKey = Key(0x04000001);
    private static readonly EntityKey UninitializedStaticFieldKey = Key(0x04000002);
    private static readonly EntityKey GenericTypeKey = Key(0x02000002);
    private static readonly EntityKey ValueTypeKey = Key(0x02000003);
    private static readonly EntityKey DelegateTypeKey = Key(0x02000004);
    private static readonly EntityKey EnumTypeKey = Key(0x02000005);
    private static readonly EntityKey DelegateInvokeKey = Key(0x0600000d);
    private static readonly CliTypeIdentity PairType =
        CliTypeIdentity.Named(Assembly, "Roots", "Pair", isValueType: true);

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void DelegateCallsPublishRootsAndPropagateCollectionAcrossCallerKinds(
        bool instanceOperand, int dispatchShape)
    {
        var program = new FakeProgram(delegateType: true);
        var invoke = program.GetMethod(DelegateInvokeKey);
        Assert.False(invoke.HasBody);
        var owner = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(Assembly, "Roots", "CustomCallback`1", false),
            [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);
        var invokeInstance = Instance(invoke, owner);
        var call = I(1, CilOperation.CallVirtual, instanceOperand
            ? new CilOperand.MethodInstance(invokeInstance)
            : new CilOperand.Entity(DelegateInvokeKey));
        var entry = Structured(program, program.GetMethod(EntryKey),
            I(0, CilOperation.LoadNull), call, I(2, CilOperation.Return));
        var caller = Structured(program, program.GetMethod(AllocatorKey),
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(EntryKey)),
            I(2, CilOperation.Return));
        var leaf = Structured(program, program.GetMethod(LeafKey), I(0, CilOperation.Return));
        var closedCaller = Instance(Method(Key(0x0600000e)), owner);
        var closedBody = StructuredInstance(program, closedCaller,
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(2, CilOperation.Return));
        var dispatch = new Dictionary<string, DispatchCallSiteModel>();
        if (dispatchShape != 0)
        {
            dispatch.Add(entry.Method.CanonicalName + "@00000001", new(
                entry.Method.CanonicalName, 1, invokeInstance,
                dispatchShape == 1 ? [] : [new(owner, leaf.Method)]));
        }

        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            new Dictionary<EntityKey, StructuredMethod>
            {
                [EntryKey] = entry,
                [AllocatorKey] = caller,
                [LeafKey] = leaf,
            },
            new Dictionary<string, StructuredMethod> { [closedCaller.CanonicalName] = closedBody },
            dispatch));

        Assert.Contains(EntryKey, capabilities.Methods);
        Assert.Contains(AllocatorKey, capabilities.Methods);
        Assert.DoesNotContain(LeafKey, capabilities.Methods);
        Assert.DoesNotContain(DelegateInvokeKey, capabilities.Methods);
        Assert.Contains(closedCaller.CanonicalName, capabilities.ConstructedMethods);
        var decisions = ThroughContract(new RootDecisionClassifier(program, program, program,
            Lookups.Of(dispatch), new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));
        Assert.True(decisions.Decide(new(entry, 0, call, Lookups.Of(new HashSet<EntityKey>()), Lookups.Of(new HashSet<string>()))));
    }

    [Theory]
    [InlineData(false, false, "Invoke")]
    [InlineData(true, true, "Invoke")]
    [InlineData(true, false, "Other")]
    public void DelegateSafepointsExcludeOrdinaryNamesStaticMethodsAndOtherMembers(
        bool delegateType, bool isStatic, string name)
    {
        var program = new FakeProgram(delegateType: delegateType,
            delegateMethodName: name, delegateMethodStatic: isStatic);
        var call = I(1, CilOperation.Call, new CilOperand.Entity(DelegateInvokeKey));
        var body = Structured(program, program.GetMethod(EntryKey),
            isStatic ? I(0, CilOperation.Nop) : I(0, CilOperation.LoadNull),
            call, I(2, CilOperation.Return));

        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = body },
            ImmutableDictionary<string, StructuredMethod>.Empty,
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Empty(capabilities.Methods);
        Assert.Empty(capabilities.ConstructedMethods);
        Assert.False(CreateRootDecisions(program).Decide(new(
            body, 0, call, Lookups.Of(new HashSet<EntityKey>()), Lookups.Of(new HashSet<string>()))));
    }

    private static IRootDecisionClassifier ThroughContract(IRootDecisionClassifier classifier) => classifier;

    [Theory]
    [InlineData("InternalGetValues", false)]
    [InlineData("InternalGetValues", true)]
    [InlineData("InternalGetValuesAsUnderlyingType", false)]
    [InlineData("InternalGetValuesAsUnderlyingType", true)]
    [InlineData("InternalGetNames", false)]
    [InlineData("InternalGetNames", true)]
    [InlineData("InternalToObject", false)]
    [InlineData("InternalToObject", true)]
    [InlineData("InternalGetUnderlyingType", false)]
    [InlineData("InternalGetUnderlyingType", true)]
    [InlineData("ToString", false)]
    [InlineData("ToString", true)]
    [InlineData("InternalToString", false)]
    [InlineData("InternalToString", true)]
    [InlineData("InternalFormat", false)]
    [InlineData("InternalFormat", true)]
    public void EnumIntrinsicsPublishLiveReferencesAndPropagateThroughManagedWrappers(
        string methodName, bool instanceOperand)
    {
        var program = new FakeProgram(enumIntrinsicName: methodName);
        var intrinsic = program.GetMethod(ExternalKey);
        Assert.False(intrinsic.HasBody);
        var intrinsicInstance = Instance(intrinsic,
            CliTypeIdentity.Named(Assembly, "System", "Enum", false));
        var call = I(0, CilOperation.Call, instanceOperand
            ? new CilOperand.MethodInstance(intrinsicInstance)
            : new CilOperand.Entity(ExternalKey));
        var wrapper = Structured(program, program.GetMethod(EntryKey),
            call, I(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(2, CilOperation.Pop), I(3, CilOperation.Return));
        var caller = Structured(program, program.GetMethod(AllocatorKey),
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(EntryKey)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.Pop), I(4, CilOperation.Return));
        var owner = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(Assembly, "Roots", "Caller`1", false),
            [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);
        var closedCaller = Instance(program.GetMethod(AllocatorKey), owner);
        var closedBody = StructuredInstance(program, closedCaller,
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(EntryKey)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.Pop), I(4, CilOperation.Return));
        var leaf = Structured(program, program.GetMethod(LeafKey), I(0, CilOperation.Return));
        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            new Dictionary<EntityKey, StructuredMethod>
            {
                [EntryKey] = wrapper,
                [AllocatorKey] = caller,
                [LeafKey] = leaf,
            },
            new Dictionary<string, StructuredMethod> { [closedCaller.CanonicalName] = closedBody },
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(EntryKey, capabilities.Methods);
        Assert.Contains(AllocatorKey, capabilities.Methods);
        Assert.DoesNotContain(LeafKey, capabilities.Methods);
        Assert.Contains(closedCaller.CanonicalName, capabilities.ConstructedMethods);
        foreach (var (body, offset) in new[] { (wrapper, 0), (caller, 1), (closedBody, 1) })
        {
            var roots = CreateAnalyzer(program).Analyze(new(
                body, Lookups.Of(capabilities.Methods), Lookups.Of(capabilities.ConstructedMethods)));
            Assert.Contains(new RootSource(RootSourceKind.Argument, 0), roots.Safepoints[offset].Roots);
        }
    }

    // Issue 144 and its class: the runtime allocates these clones and
    // conversions, so a call to one publishes the live references its caller
    // holds, such as the new invocation list a multicast delegate's clone
    // takes, and every caller up the chain allocates too.
    [Theory]
    [InlineData("System", "DelegateRuntime", "Clone", false)]
    [InlineData("System", "DelegateRuntime", "Clone", true)]
    [InlineData("System", "Array", "InternalClone", false)]
    [InlineData("System", "Array", "InternalCloneRange", true)]
    [InlineData("System", "Array", "InternalCopy", false)]
    [InlineData("System", "Array", "InternalCopy", true)]
    [InlineData("System.Runtime.CompilerServices", "RuntimeHelpersRuntime", "CloneBoxedValue", false)]
    [InlineData("System", "Nullable", "GetUnderlyingType", true)]
    public void RuntimeClonesPublishLiveReferencesAndPropagateThroughManagedWrappers(
        string ns, string typeName, string methodName, bool instanceOperand)
    {
        var program = new FakeProgram(enumIntrinsicName: methodName, intrinsicNamespace: ns, intrinsicTypeName: typeName);
        var intrinsicInstance = Instance(program.GetMethod(ExternalKey), CliTypeIdentity.Named(Assembly, ns, typeName, false));
        var call = I(0, CilOperation.Call, instanceOperand
            ? new CilOperand.MethodInstance(intrinsicInstance)
            : new CilOperand.Entity(ExternalKey));
        // The wrapper still holds its argument after the call, as
        // NewMulticastDelegate holds the invocation list across the clone.
        var wrapper = Structured(program, program.GetMethod(EntryKey),
            call, I(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(2, CilOperation.Pop), I(3, CilOperation.Return));
        var caller = Structured(program, program.GetMethod(AllocatorKey),
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(EntryKey)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.Pop), I(4, CilOperation.Return));
        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = wrapper, [AllocatorKey] = caller },
            new Dictionary<string, StructuredMethod>(),
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(EntryKey, capabilities.Methods);
        Assert.Contains(AllocatorKey, capabilities.Methods);
        foreach (var (body, offset) in new[] { (wrapper, 0), (caller, 1) })
        {
            var roots = CreateAnalyzer(program).Analyze(new(body, Lookups.Of(capabilities.Methods), Lookups.Of(capabilities.ConstructedMethods)));
            Assert.Contains(new RootSource(RootSourceKind.Argument, 0), roots.Safepoints[offset].Roots);
        }
    }

    [Theory]
    [InlineData("ToString", false, 0, true)]
    [InlineData("ToString", false, 1, true)]
    [InlineData("ToString", false, 2, true)]
    [InlineData("ToString", true, 0, true)]
    [InlineData("ToString", true, 1, true)]
    [InlineData("ToString", true, 2, true)]
    [InlineData("InternalToInt32", false, 0, false)]
    [InlineData("InternalToInt32", true, 0, false)]
    [InlineData("InternalToInt32", true, 2, false)]
    // A receiver a patch may add may run a method that collects.
    [InlineData("InternalToInt32", true, 3, true)]
    public void IntrinsicAllocationPrecedesDispatchAndIncludesIntrinsicDispatchTargets(
        string methodName, bool instanceOperand, int dispatchShape, bool expected)
    {
        var program = new FakeProgram(enumIntrinsicName: methodName, enumIntrinsicStatic: false);
        var owner = CliTypeIdentity.Named(Assembly, "System", "Enum", false);
        var intrinsic = Instance(program.GetMethod(ExternalKey), owner);
        var declaration = dispatchShape == 0
            ? Instance(program.GetMethod(ReferenceVirtualKey),
                CliTypeIdentity.Named(Assembly, "System", "Object", false))
            : intrinsic;
        var call = I(1, CilOperation.CallVirtual, instanceOperand
            ? new CilOperand.MethodInstance(declaration)
            : new CilOperand.Entity(declaration.Definition.Key));
        var entry = Structured(program, program.GetMethod(EntryKey),
            I(0, CilOperation.LoadNull), call,
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.Pop), I(4, CilOperation.Return));
        var caller = Structured(program, program.GetMethod(AllocatorKey),
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(EntryKey)),
            I(2, CilOperation.Return));
        var leaf = Instance(program.GetMethod(ReferenceVirtualKey), declaration.DeclaringType);
        var dispatch = new Dictionary<string, DispatchCallSiteModel>
        {
            [entry.Method.CanonicalName + "@00000001"] = new(entry.Method.CanonicalName,
                1, declaration, dispatchShape switch
                {
                    0 => [new(owner, intrinsic)],
                    1 => [],
                    _ => [new(leaf.DeclaringType, leaf)],
                })
            { OpenReceivers = dispatchShape == 3 },
        };
        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = entry, [AllocatorKey] = caller },
            ImmutableDictionary<string, StructuredMethod>.Empty, dispatch));
        var classifier = ThroughContract(new RootDecisionClassifier(program, program, program,
            Lookups.Of(dispatch), new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));

        Assert.Equal(expected, capabilities.Methods.Contains(EntryKey));
        Assert.Equal(expected, capabilities.Methods.Contains(AllocatorKey));
        Assert.Equal(expected, classifier.Decide(new(entry, 0, call,
            Lookups.Of(capabilities.Methods), Lookups.Of(capabilities.ConstructedMethods))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeCallsRequireRootsAndPropagateAllocationToManagedCallers(bool instanceOperand)
    {
        var program = new FakeProgram();
        var native = program.GetMethod(NativeKey);
        Assert.False(native.HasBody);
        var nativeInstance = Instance(native, CliTypeIdentity.Named(Assembly, "Roots", "Object", false));
        var call = I(0, CilOperation.Call, instanceOperand
            ? new CilOperand.MethodInstance(nativeInstance)
            : new CilOperand.Entity(NativeKey));
        var entry = Structured(program, Method(EntryKey), call, I(1, CilOperation.Return));
        var caller = Structured(program, Method(AllocatorKey),
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(EntryKey)),
            I(2, CilOperation.Return));
        var leaf = Structured(program, Method(LeafKey), I(0, CilOperation.Return));
        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            new Dictionary<EntityKey, StructuredMethod>
            {
                [EntryKey] = entry,
                [AllocatorKey] = caller,
                [LeafKey] = leaf,
            },
            ImmutableDictionary<string, StructuredMethod>.Empty,
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(EntryKey, capabilities.Methods);
        Assert.Contains(AllocatorKey, capabilities.Methods);
        Assert.DoesNotContain(LeafKey, capabilities.Methods);
        Assert.DoesNotContain(NativeKey, capabilities.Methods);
        Assert.True(CreateRootDecisions(program).Decide(new(
            entry, Assert.Single(entry.ControlFlow.Graph.Blocks).Index, call,
            Lookups.Of(new HashSet<EntityKey>()), Lookups.Of(new HashSet<string>()))));
    }

    [Theory]
    [InlineData(CilOperation.NewRectangularArray)]
    [InlineData(CilOperation.NewBoundedRectangularArray)]
    public void RectangularAllocationCapabilityPropagatesToCallers(CilOperation operation)
    {
        var program = new FakeProgram();
        var array = CliTypeIdentity.Array(CliTypeIdentity.FromStackKind(CliValueKind.I4), 1);
        var instructions = new List<CilInstruction>();
        if (operation == CilOperation.NewBoundedRectangularArray)
            instructions.Add(I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(-2)));
        instructions.AddRange([
            I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(2, operation, new CilOperand.TypeIdentity(array)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.Return),
        ]);
        var allocator = StructuredWithLocals(program, Method(AllocatorKey), [], 2,
            instructions[0], [.. instructions.Skip(1)]);
        var caller = Structured(program, Method(EntryKey),
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(2, CilOperation.Return));

        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            new Dictionary<EntityKey, StructuredMethod> { [AllocatorKey] = allocator, [EntryKey] = caller },
            ImmutableDictionary<string, StructuredMethod>.Empty,
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(AllocatorKey, capabilities.Methods);
        Assert.Contains(EntryKey, capabilities.Methods);
        var roots = CreateAnalyzer(program).Analyze(new(allocator, Lookups.Of(capabilities.Methods.ToHashSet()), Lookups.Of(new HashSet<string>())));
        Assert.True(roots.Safepoints.ContainsKey(2));
    }

    [Fact]
    public void AllocationCapabilityPropagatesTransitivelyButNotToLeafMethods()
    {
        var program = new FakeProgram();
        var methods = new Dictionary<EntityKey, StructuredMethod>
        {
            [EntryKey] = Structured(program, Method(EntryKey),
                I(0, CilOperation.LoadString, new CilOperand.UserString("root")),
                I(1, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
                I(2, CilOperation.Return)),
            [AllocatorKey] = StructuredWithLocals(
                program,
                Method(AllocatorKey),
                [CliValueKind.ManagedReference],
                1,
                I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
                I(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
                I(3, CilOperation.Return)),
            [ConstructorKey] = Structured(program, Method(ConstructorKey, isStatic: false, name: ".ctor"),
                I(0, CilOperation.Return)),
            [LeafKey] = Structured(program, Method(LeafKey), I(0, CilOperation.Return)),
        }.ToImmutableDictionary();

        var allocationAnalyzer = CreateAllocationAnalyzer(program);
        var capabilities = allocationAnalyzer.Analyze(
            new AllocationCapabilityAnalysisRequest(
                methods,
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(AllocatorKey, capabilities.Methods);
        Assert.Contains(EntryKey, capabilities.Methods);
        Assert.DoesNotContain(ConstructorKey, capabilities.Methods);
        Assert.DoesNotContain(LeafKey, capabilities.Methods);
        Assert.Equal(Tokens(AllocatorKey, EntryKey), Tokens([.. capabilities.ReturnsAfterCollecting]));
        Assert.Throws<ArgumentNullException>(() =>
            new AllocationCapabilityAnalyzer(
                null!,
                program,
                program,
                new RuntimeAllocationSafepointClassifier(),
                EmptyIntrinsics.Instance,
                program, Triggers(program),
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier()));
        Assert.Throws<ArgumentNullException>(() =>
            new AllocationCapabilityAnalyzer(
                program,
                null!,
                program,
                new RuntimeAllocationSafepointClassifier(),
                EmptyIntrinsics.Instance,
                program, Triggers(program),
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier()));
        Assert.Throws<ArgumentNullException>(() =>
            new AllocationCapabilityAnalyzer(
                program,
                program,
                null!,
                new RuntimeAllocationSafepointClassifier(),
                EmptyIntrinsics.Instance,
                program, Triggers(program),
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier()));
        Assert.Throws<ArgumentNullException>(() =>
            new AllocationCapabilityAnalyzer(
                program,
                program,
                program,
                null!,
                EmptyIntrinsics.Instance,
                program, Triggers(program),
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier()));
        Assert.Throws<ArgumentNullException>(() =>
            new AllocationCapabilityAnalyzer(program, program, program,
                new RuntimeAllocationSafepointClassifier(), null!, program, Triggers(program),
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier()));
        Assert.Throws<ArgumentNullException>(() =>
            new AllocationCapabilityAnalyzer(
                program,
                program,
                program,
                new RuntimeAllocationSafepointClassifier(),
                EmptyIntrinsics.Instance,
                null!, Triggers(program),
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier()));
        Assert.Throws<ArgumentNullException>(() =>
            new AllocationCapabilityAnalyzer(program, program, program,
                new RuntimeAllocationSafepointClassifier(), EmptyIntrinsics.Instance, program,
                Triggers(program),
                StaticInitialization(program, program), null!, new UnconditionalSafepointClassifier()));
        Assert.Throws<ArgumentNullException>(() =>
            new AllocationCapabilityAnalyzer(program, program, program,
                new RuntimeAllocationSafepointClassifier(), EmptyIntrinsics.Instance, program,
                Triggers(program),
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), null!));
        Assert.Throws<ArgumentNullException>(() => new CollectionReturnPathAnalyzer().Analyze(null!));
        Assert.Throws<ArgumentNullException>(() =>
            allocationAnalyzer.Analyze(null!));
        Assert.Throws<ArgumentNullException>(() =>
            new AllocationCapabilityAnalyzer(program, program, program,
                new RuntimeAllocationSafepointClassifier(), EmptyIntrinsics.Instance, program, null!,
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier()));
        Assert.Throws<ArgumentNullException>(() =>
            new AllocationCapabilityAnalyzer(program, program, program,
                new RuntimeAllocationSafepointClassifier(), EmptyIntrinsics.Instance, program,
                Triggers(program), null!, new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier()));
        Assert.Throws<ArgumentNullException>(() =>
            allocationAnalyzer.Analyze(new AllocationCapabilityAnalysisRequest(
                null!,
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty)));
        Assert.Throws<ArgumentNullException>(() =>
            allocationAnalyzer.Analyze(new AllocationCapabilityAnalysisRequest(
                ImmutableDictionary<EntityKey, StructuredMethod>.Empty,
                ImmutableDictionary<string, StructuredMethod>.Empty,
                null!)));
    }

    // Collection reaches a caller however many calls away it is, and returning after collecting reaches each caller
    // that returns after the call; a method that calls only itself and never collects stays out of both.
    [Fact]
    public void AllocationCapabilityReachesEveryLevelOfCallersButNoCycleThatNeverCollects()
    {
        var program = new FakeProgram();
        var methods = new Dictionary<EntityKey, StructuredMethod>
        {
            [EntryKey] = Structured(program, Method(EntryKey),
                I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(1, CilOperation.Return)),
            [LeafKey] = Structured(program, Method(LeafKey),
                I(0, CilOperation.LoadString, new CilOperand.UserString("receiver")),
                I(1, CilOperation.Call, new CilOperand.Entity(ReferenceVirtualKey)),
                I(2, CilOperation.Return)),
            [ReferenceVirtualKey] = Structured(program, Method(ReferenceVirtualKey, isStatic: false),
                I(0, CilOperation.LoadString, new CilOperand.UserString("root")),
                I(1, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
                I(2, CilOperation.Return)),
            [AllocatorKey] = StructuredWithLocals(
                program,
                Method(AllocatorKey),
                [CliValueKind.ManagedReference],
                1,
                I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
                I(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
                I(3, CilOperation.Return)),
            [ConstructorKey] = StructuredWithLocals(program,
                Method(ConstructorKey, isStatic: false, name: ".ctor", parameters: [CliValueKind.I4]), [], 2,
                I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(1, CilOperation.LoadArgument, new CilOperand.Index(1)),
                I(2, CilOperation.Call, new CilOperand.Entity(ConstructorKey)),
                I(3, CilOperation.Return)),
        }.ToImmutableDictionary();

        var capabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                methods,
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        int[] collecting = Tokens(EntryKey, LeafKey, ReferenceVirtualKey, AllocatorKey);
        Assert.Equal(collecting, Tokens([.. capabilities.Methods]));
        Assert.Equal(collecting, Tokens([.. capabilities.ReturnsAfterCollecting]));
    }

    // A method that allocates only what it throws collects, but never returns after collecting, and neither does one
    // that calls it where nothing here catches what it throws: a call to either needs its caller's roots only where a
    // handler there reads them.
    [Fact]
    public void ThrowOnlyCollectorsDoNotReturnAfterCollecting()
    {
        var program = new FakeProgram();
        var methods = new Dictionary<EntityKey, StructuredMethod>
        {
            [AllocatorKey] = Structured(program, Method(AllocatorKey, parameters: [CliValueKind.ManagedReference]),
                I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
                I(2, CilOperation.Throw)),
            [LeafKey] = Structured(program, Method(LeafKey),
                I(0, CilOperation.LoadNull),
                I(1, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
                I(2, CilOperation.Return)),
            [EntryKey] = Structured(program, Method(EntryKey, parameters: [CliValueKind.ManagedReference]),
                I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(1, CilOperation.Return)),
            [ConstructorKey] = Structured(program, Method(ConstructorKey, isStatic: false, name: ".ctor"),
                I(0, CilOperation.Return)),
        }.ToImmutableDictionary();

        var capabilities = Capabilities(program, methods);

        Assert.Equal(Tokens(AllocatorKey, EntryKey, LeafKey), Tokens([.. capabilities.Methods]));
        Assert.Empty(capabilities.ReturnsAfterCollecting);
    }

    // A raise collects (the runtime allocates the exception): where a catch, or a filter's handler, takes it and the
    // method returns, the method returns after collecting though it allocates nothing, and so does a caller that can
    // return after calling it. A finally an exception enters keeps unwinding, so it returns nothing.
    [Theory]
    [InlineData("catch", true)]
    [InlineData("filter", true)]
    [InlineData("finally", false)]
    public void ARaiseAHandlerReturnsFromCollectsAndReturns(string handler, bool returns)
    {
        var program = new FakeProgram();
        var entry = Method(EntryKey, parameters: [CliValueKind.ManagedReference]);
        CilMethodBody body = handler switch
        {
            "catch" => new(entry, 1, [],
            [
                I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(1, CilOperation.Leave, new CilOperand.BranchTarget(4)),
                I(2, CilOperation.Pop),
                I(3, CilOperation.Leave, new CilOperand.BranchTarget(4)),
                I(4, CilOperation.Return),
            ])
            {
                ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 2, 2, 2, TypeKey, null)],
            },
            "filter" => new(entry, 1, [],
            [
                I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(1, CilOperation.Leave, new CilOperand.BranchTarget(7)),
                I(2, CilOperation.Pop),
                I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                I(4, CilOperation.EndFilter),
                I(5, CilOperation.Pop),
                I(6, CilOperation.Leave, new CilOperand.BranchTarget(7)),
                I(7, CilOperation.Return),
            ])
            {
                ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 2, 5, 2, null, 2)],
            },
            _ => new(entry, 1, [],
            [
                I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(1, CilOperation.Leave, new CilOperand.BranchTarget(3)),
                I(2, CilOperation.EndFinally),
                I(3, CilOperation.Return),
            ])
            {
                ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)],
            },
        };
        var methods = new Dictionary<EntityKey, StructuredMethod>
        {
            [EntryKey] = CreateStructuredMethod(new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(CreateGraphBuilder().Build(
                    body with { MethodInstance = DirectInstance(program, entry) }))),
            [AllocatorKey] = Structured(program, Method(AllocatorKey, parameters: [CliValueKind.ManagedReference]),
                I(0, CilOperation.LoadNull),
                I(1, CilOperation.Call, new CilOperand.Entity(EntryKey)),
                I(2, CilOperation.Return)),
            [LeafKey] = Structured(program, Method(LeafKey), I(0, CilOperation.Return)),
        }.ToImmutableDictionary();

        var capabilities = Capabilities(program, methods);

        var expected = returns ? Tokens(AllocatorKey, EntryKey) : [];
        Assert.Equal(expected, Tokens([.. capabilities.ReturnsAfterCollecting]));
        Assert.Equal(expected, Tokens([.. capabilities.Methods]));
    }

    // A finally a leave runs goes on to the leave's target, so an allocation in it is followed by the method's return,
    // though nothing in its protected block may raise to enter it: the method, and a caller that returns after calling
    // it, return after collecting.
    [Fact]
    public void AnAllocationInAFinallyALeaveRunsReturnsAfterCollecting()
    {
        var program = new FakeProgram();
        var entry = Method(EntryKey, parameters: [CliValueKind.ManagedReference]);
        CilMethodBody body = new(entry, 1, [],
        [
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(2, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.EndFinally),
            I(5, CilOperation.Return),
        ])
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 4, null, null)],
        };
        var methods = new Dictionary<EntityKey, StructuredMethod>
        {
            [EntryKey] = CreateStructuredMethod(new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(CreateGraphBuilder().Build(
                    body with { MethodInstance = DirectInstance(program, entry) }))),
            [AllocatorKey] = Structured(program, Method(AllocatorKey, parameters: [CliValueKind.ManagedReference]),
                I(0, CilOperation.LoadNull),
                I(1, CilOperation.Call, new CilOperand.Entity(EntryKey)),
                I(2, CilOperation.Return)),
            [ConstructorKey] = Structured(program, Method(ConstructorKey, isStatic: false, name: ".ctor"),
                I(0, CilOperation.Return)),
        }.ToImmutableDictionary();

        var capabilities = Capabilities(program, methods);

        Assert.Equal(Tokens(AllocatorKey, EntryKey), Tokens([.. capabilities.ReturnsAfterCollecting]));
    }

    private static int[] Tokens(params EntityKey[] keys) => [.. keys.Select(static key => key.MetadataToken).Order()];

    private static AllocationCapabilities Capabilities(
        FakeProgram program,
        ImmutableDictionary<EntityKey, StructuredMethod> methods) =>
        CreateAllocationAnalyzer(program).Analyze(new AllocationCapabilityAnalysisRequest(
            methods,
            ImmutableDictionary<string, StructuredMethod>.Empty,
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

    [Fact]
    public void AllocationCapabilityTreatsIntrinsicManagedFallbackBodiesAsOpaque()
    {
        var program = new FakeProgram();
        var intrinsic = Structured(
            program,
            Method(LeafKey),
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Return));
        var caller = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
            I(1, CilOperation.Return));
        var analyzer = new AllocationCapabilityAnalyzer(
            program,
            program,
            program,
            new RuntimeAllocationSafepointClassifier(),
            new SingleIntrinsic(LeafKey),
            program, Triggers(program),
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier());

        var capabilities = analyzer.Analyze(new AllocationCapabilityAnalysisRequest(
            new Dictionary<EntityKey, StructuredMethod>
            {
                [EntryKey] = caller,
                [LeafKey] = intrinsic,
            },
            ImmutableDictionary<string, StructuredMethod>.Empty,
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.DoesNotContain(LeafKey, capabilities.Methods);
        Assert.DoesNotContain(EntryKey, capabilities.Methods);
    }

    [Fact]
    public void ConstructedAllocationCapabilityAndRootMapsUseCanonicalMethodIdentity()
    {
        var program = new FakeProgram();
        var declaringType = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(Assembly, "Roots", "Box`1", isValueType: false),
            [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
        var constructor = Instance(
            Method(ConstructorKey, isStatic: false, name: ".ctor",
                parameters: [CliValueKind.I4]),
            declaringType);
        var allocator = Instance(Method(AllocatorKey), declaringType);
        var caller = Instance(Method(EntryKey), declaringType);
        var leaf = Instance(Method(LeafKey), declaringType);

        var allocatorBody = StructuredInstanceWithLocals(
            program,
            allocator,
            [CliValueKind.ManagedReference],
            1,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
            I(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(3, CilOperation.Return));
        var callerBody = StructuredInstance(
            program,
            caller,
            I(0, CilOperation.Call, new CilOperand.MethodInstance(allocator)),
            I(1, CilOperation.Return));
        var leafBody = StructuredInstance(
            program,
            leaf,
            I(0, CilOperation.Return));
        var methods = new Dictionary<string, StructuredMethod>
        {
            [allocator.CanonicalName] = allocatorBody,
            [caller.CanonicalName] = callerBody,
            [leaf.CanonicalName] = leafBody,
        };

        var allocationAnalyzer = CreateAllocationAnalyzer(program);
        var allocating = allocationAnalyzer.Analyze(
            new AllocationCapabilityAnalysisRequest(
                ImmutableDictionary<EntityKey, StructuredMethod>.Empty,
                methods,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(allocator.CanonicalName, allocating.ConstructedMethods);
        Assert.Contains(caller.CanonicalName, allocating.ConstructedMethods);
        Assert.DoesNotContain(leaf.CanonicalName, allocating.ConstructedMethods);
        Assert.Throws<ArgumentNullException>(() =>
            allocationAnalyzer.Analyze(
                new AllocationCapabilityAnalysisRequest(
                    ImmutableDictionary<EntityKey, StructuredMethod>.Empty,
                    null!,
                    ImmutableDictionary<string, DispatchCallSiteModel>.Empty)));

        var map = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            allocatorBody,
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string> { constructor.CanonicalName })));
        var safepoint = Assert.Single(map.Safepoints).Value;
        Assert.Empty(safepoint.Roots);
        Assert.Equal(
            new RootSource(RootSourceKind.AllocationTemporary, 0),
            Assert.Single(safepoint.ConstructorCallRoots));
        Assert.Throws<ArgumentNullException>(() =>
            CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
                allocatorBody,
                Lookups.Of(new HashSet<EntityKey>()),
                null!)));
    }

    [Fact]
    public void ConstructedStaticInitializationIsAnAllocatingSafepoint()
    {
        var program = new FakeProgram();
        var genericType = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(Assembly, "Roots", "Cache`1", isValueType: false),
            [CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference,
                isValueType: false)]);
        var field = new FieldInstanceModel(
            program.GetField(StaticFieldKey),
            genericType,
            CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference,
                isValueType: false));
        var initializer = Instance(program.GetMethod(StaticInitializerKey), genericType);
        var caller = Instance(program.GetMethod(EntryKey), genericType);
        var initializerBody = StructuredInstanceWithLocals(
            program,
            initializer,
            [CliValueKind.ManagedReference],
            1,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(3, CilOperation.Return));
        var callerBody = StructuredInstanceWithLocals(
            program,
            caller,
            [CliValueKind.ManagedReference],
            1,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.LoadStaticField, new CilOperand.FieldInstance(field)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(5, CilOperation.Pop),
            I(6, CilOperation.Return));
        var constructedMethods = new Dictionary<string, StructuredMethod>
        {
            [initializer.CanonicalName] = initializerBody,
            [caller.CanonicalName] = callerBody,
        };

        var allocationAnalyzer = CreateAllocationAnalyzer(program);
        var capabilities = allocationAnalyzer.Analyze(
            new AllocationCapabilityAnalysisRequest(
                ImmutableDictionary<EntityKey, StructuredMethod>.Empty,
                constructedMethods,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));
        var map = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            callerBody,
            Lookups.Of(capabilities.Methods),
            Lookups.Of(capabilities.ConstructedMethods)));

        Assert.Contains(initializer.CanonicalName, capabilities.ConstructedMethods);
        Assert.Contains(caller.CanonicalName, capabilities.ConstructedMethods);
        Assert.Contains(
            new RootSource(RootSourceKind.Local, 0),
            map.Safepoints[2].Roots);
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(0, true, false)]
    [InlineData(1, false, false)]
    [InlineData(1, true, false)]
    [InlineData(2, false, false)]
    [InlineData(2, true, false)]
    [InlineData(2, true, true)]
    public void StaticLeafCallsRootLiveLocalsAndArgumentsForTheirExactInitializer(
        int operandShape, bool allocates, bool differentClosedOwner)
    {
        var program = new FakeProgram(leafHasInitializer: true);
        var owner = CliTypeIdentity.Named(Assembly, "Roots", "Cache`1", false);
        if (operandShape == 2)
            owner = CliTypeIdentity.GenericInstantiation(owner,
                [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
        var initializerOwner = differentClosedOwner
            ? CliTypeIdentity.GenericInstantiation(owner.ElementType!,
                [CliTypeIdentity.Primitive("i8", CliValueKind.I8)])
            : owner;
        var leaf = Instance(program.GetMethod(LeafKey), owner);
        var initializer = Instance(program.GetMethod(StaticInitializerKey), initializerOwner);
        var initializerBody = allocates
            ? StructuredInstance(program, initializer,
                I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
                I(2, CilOperation.Pop), I(3, CilOperation.Return))
            : StructuredInstance(program, initializer, I(0, CilOperation.Return));
        var caller = StructuredWithLocals(program, program.GetMethod(EntryKey),
            [CliValueKind.ManagedReference], 1,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(3, CilOperation.Call, operandShape == 0
                ? new CilOperand.Entity(LeafKey) : new CilOperand.MethodInstance(leaf)),
            I(4, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(5, CilOperation.Pop), I(6, CilOperation.Return));
        var direct = new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = caller };
        var constructed = new Dictionary<string, StructuredMethod>();
        if (operandShape == 2)
            constructed.Add(initializer.CanonicalName, initializerBody);
        else
            direct.Add(StaticInitializerKey, initializerBody);

        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            direct, constructed, ImmutableDictionary<string, DispatchCallSiteModel>.Empty));
        var map = CreateAnalyzer(program).Analyze(new(
            caller, Lookups.Of(capabilities.Methods), Lookups.Of(capabilities.ConstructedMethods)));

        var expected = !differentClosedOwner;
        Assert.Equal(expected, capabilities.Methods.Contains(EntryKey));
        Assert.Equal(expected, map.Safepoints.ContainsKey(3));
        if (expected)
        {
            // The value passed is a copy of the local, whose own root keeps the object.
            Assert.Equal([new RootSource(RootSourceKind.Local, 0)], map.Safepoints[3].Roots);
        }
    }

    // A stack value that copies a variable needs no root of its own only where the variable is one: past its last use, or
    // once another value is stored to it, the copy is all that keeps the object.
    [Theory]
    [InlineData("live", RootSourceKind.Local)]
    [InlineData("dead", RootSourceKind.EvaluationStack)]
    [InlineData("stored", RootSourceKind.EvaluationStack, RootSourceKind.Local)]
    public void ACopyOfAVariableIsARootOnlyWhereTheVariableIsNone(string variable, params RootSourceKind[] expected)
    {
        var program = new FakeProgram(leafHasInitializer: true);
        var use = variable == "dead" ? I(8, CilOperation.LoadNull) : I(8, CilOperation.LoadLocal, new CilOperand.Index(0));
        CilInstruction[] stored = variable == "stored"
            ? [I(3, CilOperation.LoadArgument, new CilOperand.Index(0)), I(4, CilOperation.StoreLocal, new CilOperand.Index(0))]
            : [I(3, CilOperation.Nop), I(4, CilOperation.Nop)];
        var caller = StructuredWithLocals(program, program.GetMethod(EntryKey), [CliValueKind.ManagedReference], 2,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.LoadLocal, new CilOperand.Index(0)), stored[0], stored[1],
            I(5, CilOperation.LoadNull), I(6, CilOperation.Call, new CilOperand.Entity(LeafKey)), I(7, CilOperation.Pop),
            use, I(9, CilOperation.Pop), I(10, CilOperation.Return));

        var map = CreateAnalyzer(program).Analyze(new(caller, Lookups.Of(new HashSet<EntityKey> { LeafKey }), Lookups.Of(new HashSet<string>())));

        Assert.Equal(expected.Order(), map.Safepoints[6].Roots.Select(static root => root.Kind).Order());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void BeforeFieldInitStaticCallsDoNotAcquireTheirOwnersInitializerDependency(
        int operandShape)
    {
        var program = new FakeProgram(leafHasInitializer: true, beforeFieldInit: true);
        var owner = CliTypeIdentity.Named(Assembly, "Roots", "Cache`1", false);
        if (operandShape == 2)
        {
            owner = CliTypeIdentity.GenericInstantiation(owner,
                [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
        }
        var leaf = Instance(program.GetMethod(LeafKey), owner);
        var initializer = Instance(program.GetMethod(StaticInitializerKey), owner);
        var initializerBody = StructuredInstance(program, initializer,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(2, CilOperation.Pop), I(3, CilOperation.Return));
        var caller = Structured(program, program.GetMethod(EntryKey),
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, operandShape == 0
                ? new CilOperand.Entity(LeafKey) : new CilOperand.MethodInstance(leaf)),
            I(2, CilOperation.Return));
        var direct = new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = caller };
        var constructed = new Dictionary<string, StructuredMethod>();
        if (operandShape == 2)
            constructed.Add(initializer.CanonicalName, initializerBody);
        else
            direct.Add(StaticInitializerKey, initializerBody);

        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            direct, constructed, ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.DoesNotContain(EntryKey, capabilities.Methods);
        Assert.Empty(CreateAnalyzer(program).Analyze(new(
            caller, Lookups.Of(capabilities.Methods), Lookups.Of(capabilities.ConstructedMethods))).Safepoints);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InstanceCallsDoNotAcquireTheirOwnersInitializerDependency(bool methodInstance)
    {
        var program = new FakeProgram(leafHasInitializer: true, leafIsStatic: false);
        var owner = CliTypeIdentity.Named(Assembly, "Roots", "Cache`1", false);
        var leaf = Instance(program.GetMethod(LeafKey), owner);
        var initializer = Structured(program, program.GetMethod(StaticInitializerKey),
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(2, CilOperation.Pop), I(3, CilOperation.Return));
        var caller = Structured(program, program.GetMethod(EntryKey),
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, methodInstance
                ? new CilOperand.MethodInstance(leaf) : new CilOperand.Entity(LeafKey)),
            I(2, CilOperation.Return));
        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            new Dictionary<EntityKey, StructuredMethod>
            {
                [EntryKey] = caller,
                [StaticInitializerKey] = initializer,
            }, ImmutableDictionary<string, StructuredMethod>.Empty,
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.DoesNotContain(EntryKey, capabilities.Methods);
        Assert.Empty(CreateAnalyzer(program).Analyze(new(
            caller, Lookups.Of(capabilities.Methods), Lookups.Of(capabilities.ConstructedMethods))).Safepoints);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConstructorAndDispatchedValueCallsIncludeInitializerAllocation(bool dispatch)
    {
        var program = new FakeProgram(leafHasInitializer: true, leafIsStatic: false,
            genericOwnerIsValueType: dispatch, leafName: dispatch ? "Read" : ".ctor");
        var owner = CliTypeIdentity.Named(Assembly, "Roots", "Cache`1", dispatch);
        var target = Instance(program.GetMethod(LeafKey), owner);
        var declaration = Instance(program.GetMethod(ReferenceVirtualKey),
            CliTypeIdentity.Named(Assembly, "Roots", "Object", false));
        var call = I(1, dispatch ? CilOperation.CallVirtual : CilOperation.Call,
            new CilOperand.MethodInstance(dispatch ? declaration : target));
        var caller = Structured(program, program.GetMethod(EntryKey),
            I(0, CilOperation.LoadNull), call, I(2, CilOperation.Return));
        var initializer = Structured(program, program.GetMethod(StaticInitializerKey),
            I(0, CilOperation.Return));
        var sites = new Dictionary<string, DispatchCallSiteModel>();
        if (dispatch)
            sites.Add(caller.Method.CanonicalName + "@00000001",
                new(caller.Method.CanonicalName, 1, declaration, [new(owner, target)]));
        var capabilities = CreateAllocationAnalyzer(program).Analyze(new(
            new Dictionary<EntityKey, StructuredMethod>
            {
                [EntryKey] = caller,
                [StaticInitializerKey] = initializer,
            }, ImmutableDictionary<string, StructuredMethod>.Empty, sites));
        var decisions = ThroughContract(new RootDecisionClassifier(program, program, program,
            Lookups.Of(sites), new RuntimeAllocationSafepointClassifier(), program,
            Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));

        Assert.Contains(EntryKey, capabilities.Methods);
        Assert.True(decisions.Decide(new(caller, 0, call,
            Lookups.Of(capabilities.Methods), Lookups.Of(capabilities.ConstructedMethods))));
    }

    [Fact]
    public void RootMapUsesLivenessStackTypesAndAllocationTemporary()
    {
        var program = new FakeProgram();
        var method = Method(
            EntryKey,
            parameters: [CliValueKind.ManagedReference, CliValueKind.I4]);
        var constructor = Instance(
            program.GetMethod(ConstructorKey),
            CliTypeIdentity.Named(
                Assembly,
                "Roots",
                "Object",
                isValueType: false));
        var structured = StructuredWithLocals(
            program,
            method,
            [
                CliValueKind.ManagedReference,
                CliValueKind.ManagedReference,
                CliValueKind.I4,
            ],
            1,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(1)),
            I(3, CilOperation.StoreLocal, new CilOperand.Index(2)),
            I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(5, CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
            I(6, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(7, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(8, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(9, CilOperation.LoadArgument, new CilOperand.Index(1)),
            I(10, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(13)),
            I(11, CilOperation.LoadLocal, new CilOperand.Index(2)),
            I(12, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(15)),
            I(13, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(14, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(16)),
            I(15, CilOperation.Return),
            I(16, CilOperation.Return));
        var analyzer = CreateAnalyzer(program);

        var map = analyzer.Analyze(new RootMapAnalysisRequest(
            structured,
            Lookups.Of(new HashSet<EntityKey> { AllocatorKey, ConstructorKey }),
            Lookups.Of(new HashSet<string>())));

        var allocation = map.Safepoints[5];
        Assert.True(allocation.Roots.AsSpan().SequenceEqual(
            [new RootSource(RootSourceKind.Local, 0)]));
        Assert.True(allocation.ConstructorCallRoots.AsSpan().SequenceEqual(
            [
                new RootSource(RootSourceKind.Local, 0),
                new RootSource(RootSourceKind.AllocationTemporary, 0),
            ]));

        // The allocator roots the argument it takes.
        var call = map.Safepoints[8];
        Assert.True(call.Roots.AsSpan().SequenceEqual(
            [new RootSource(RootSourceKind.Local, 1)]));
        Assert.Empty(call.ConstructorCallRoots);
        Assert.Equal(2, map.SlotCount);
        Assert.Equal(EntryKey, map.Method);
        Assert.Equal(0, map.Slots[new RootSource(RootSourceKind.Local, 0)]);
        Assert.Equal(0, map.Slots[new RootSource(RootSourceKind.Local, 1)]);
        Assert.Equal(1, map.Slots[new RootSource(RootSourceKind.AllocationTemporary, 0)]);
    }

    // A call that allocates and then runs managed code (bounded member execution's New and struct results) gets
    // newobj's allocation root in its constructor-call roots; an unclassified call gets none.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClassifiedAllocatingCallGetsTheAllocationTemporaryRoot(bool classified)
    {
        var program = new FakeProgram();
        var method = Method(EntryKey, parameters: [CliValueKind.ManagedReference]);
        var structured = StructuredWithLocals(
            program,
            method,
            [CliValueKind.ManagedReference],
            1,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(3, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(4, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(5, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
            I(6, CilOperation.Return),
            I(7, CilOperation.Return));
        var analyzer = new RootMapAnalyzer(
            EmptyValueLayouts.Instance,
            new StackStorageTypeAnalyzer(program, program, program, EmptyValueLayouts.Instance,
                new StackStorageContinuationAnalyzerFactory().Create(), new ExceptionalTransferClassifier()),
            new StackStorageContinuationAnalyzerFactory().Create(),
            new StackStorageAnchorPlanner(new StackStorageContinuationAnalyzerFactory().Create(), new ExceptionalTransferClassifier()),
            CreateRootDecisions(program),
            CreateCalleeArguments(program),
            new RootSlotAllocator(),
            new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(),
            new EveryConstructedObject(), new CallAt(classified ? 3 : -1));

        var map = analyzer.Analyze(new RootMapAnalysisRequest(
            structured,
            Lookups.Of(new HashSet<EntityKey> { AllocatorKey }),
            Lookups.Of(new HashSet<string>())));

        var call = map.Safepoints[3];
        if (!classified)
        {
            Assert.Empty(call.ConstructorCallRoots);
            return;
        }
        Assert.True(call.ConstructorCallRoots.AsSpan().SequenceEqual(
            [.. call.Roots, new RootSource(RootSourceKind.AllocationTemporary, 0)]));
        Assert.NotEqual(
            map.Slots[new RootSource(RootSourceKind.Local, 0)],
            map.Slots[new RootSource(RootSourceKind.AllocationTemporary, 0)]);
    }

    private sealed class CallAt(int offset) : IAllocationTemporaryCallClassifier
    {
        public bool Classify(CilInstruction instruction) => instruction.Offset == offset;
    }

    // The argument a compiled callee takes is its own to root; a value the call
    // leaves beneath it on the stack stays rooted by the caller.
    [Fact]
    public void RootMapLeavesHandedOverArgumentsToTheCallee()
    {
        var program = new FakeProgram();
        var structured = StructuredWithLocals(program, program.GetMethod(EntryKey), [], 2,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.LoadNull),
            I(2, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.Return));

        var map = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured,
            Lookups.Of(new HashSet<EntityKey> { AllocatorKey }),
            Lookups.Of(new HashSet<string>())));

        Assert.True(map.Safepoints[2].Roots.AsSpan().SequenceEqual(
            [new RootSource(RootSourceKind.EvaluationStack, 0)]));
        Assert.Equal(1, map.SlotCount);
    }

    // A null an ldnull or a literal an ldstr left beneath a call is no root: the collector never needs to see it. The
    // argument beneath it stays rooted.
    [Theory]
    [InlineData(CilOperation.LoadNull)]
    [InlineData(CilOperation.LoadString)]
    public void RootMapLeavesANullOrALiteralBeneathACallUnrooted(CilOperation unseen)
    {
        var program = new FakeProgram();
        var structured = StructuredWithLocals(program, program.GetMethod(EntryKey), [], 3,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, unseen, unseen == CilOperation.LoadString ? new CilOperand.UserString("text") : null),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(4, CilOperation.Pop),
            I(5, CilOperation.Pop),
            I(6, CilOperation.Return));

        var map = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured,
            Lookups.Of(new HashSet<EntityKey> { AllocatorKey }),
            Lookups.Of(new HashSet<string>())));

        Assert.True(map.Safepoints[3].Roots.AsSpan().SequenceEqual(
            [new RootSource(RootSourceKind.EvaluationStack, 0)]));
    }

    // Reference arguments stay rooted by the call site wherever something there
    // may collect before a compiled body receives them.
    [Theory]
    [InlineData("compiled", 1)]
    [InlineData("quiet initializer", 1)]
    [InlineData("allocating initializer", 0)]
    [InlineData("constrained", 0)]
    [InlineData("delegate", 0)]
    [InlineData("native", 0)]
    [InlineData("javascript", 0)]
    [InlineData("accessor", 0)]
    [InlineData("runtime", 0)]
    [InlineData("dispatch", 2)]
    [InlineData("dispatch initializer", 0)]
    // A patch may add targets to an open site, so those it has now decide nothing: the shared body of a call on object is
    // compiled, and any other target may not be.
    [InlineData("dispatch open", 0)]
    [InlineData("dispatch open shared initializer", 2)]
    public void ACallHandsReferenceArgumentsOnlyToACompiledCallee(string callee, int expected)
    {
        var program = new FakeProgram(
            leafHasInitializer: callee.EndsWith("initializer", StringComparison.Ordinal),
            delegateType: callee == "delegate",
            externalAccessor: callee == "accessor",
            enumIntrinsicName: callee == "runtime" ? "InternalGetValues" : null);
        var owner = CliTypeIdentity.Named(Assembly, "Roots", "Object", false);
        var declared = program.GetMethod(callee switch
        {
            "compiled" or "constrained" => AllocatorKey,
            "quiet initializer" or "allocating initializer" => LeafKey,
            "delegate" => DelegateInvokeKey,
            "native" => NativeKey,
            "javascript" => JSImportKey,
            "accessor" or "runtime" => ExternalKey,
            _ => ReferenceVirtualKey,
        });
        var target = new MethodInstanceModel(declared, owner, [],
            new MethodSignatureModel(CliValueKind.Void, [CliValueKind.ManagedReference]));
        var instructions = new List<CilInstruction>();
        if (!declared.IsStatic) instructions.Add(I(instructions.Count, CilOperation.LoadNull));
        instructions.Add(I(instructions.Count, CilOperation.LoadNull));
        if (callee == "constrained")
            instructions.Add(I(instructions.Count, CilOperation.Constrained, new CilOperand.TypeIdentity(owner)));
        var call = I(instructions.Count, declared.IsStatic ? CilOperation.Call : CilOperation.CallVirtual,
            new CilOperand.MethodInstance(target));
        var caller = StructuredWithLocals(program, Method(EntryKey), [], 2, instructions[0],
            [.. instructions.Skip(1), call, I(call.Offset + 1, CilOperation.Return)]);
        var dispatchTarget = callee.EndsWith("initializer", StringComparison.Ordinal)
            ? Instance(program.GetMethod(LeafKey), owner)
            : target;
        var dispatch = callee.StartsWith("dispatch", StringComparison.Ordinal)
            ? new Dictionary<string, DispatchCallSiteModel>
            {
                [$"{caller.Method.CanonicalName}@{call.Offset:x8}"] = new(caller.Method.CanonicalName,
                    call.Offset, target, [new DispatchTargetModel(owner, dispatchTarget)])
                {
                    OpenReceivers = callee.Contains("open", StringComparison.Ordinal),
                    SharesObjectDispatch = callee.Contains("shared", StringComparison.Ordinal),
                },
            }
            : null;
        var classifier = new CalleeArgumentRootingClassifier(program, program, dispatch is null ? null : Lookups.Of(dispatch),
            new RuntimeAllocationSafepointClassifier(), program,
            Triggers(program), InitializerAllocations(program));
        var allocating = new HashSet<EntityKey> { AllocatorKey, LeafKey, ReferenceVirtualKey };
        if (callee.EndsWith("initializer", StringComparison.Ordinal) && callee != "quiet initializer")
            allocating.Add(StaticInitializerKey);

        Assert.Equal(expected, classifier.Classify(new(caller,
            Assert.Single(caller.ControlFlow.Graph.Blocks).Index, call, Lookups.Of(allocating), Lookups.Of(new HashSet<string>()))));
    }

    [Fact]
    public void CalleeArgumentRootingRequiresEveryCollaborator()
    {
        var program = new FakeProgram();
        var safepoints = new RuntimeAllocationSafepointClassifier();
        var triggers = Triggers(program);
        var allocations = InitializerAllocations(program);
        Assert.Throws<ArgumentNullException>(() =>
            new CalleeArgumentRootingClassifier(null!, program, null, safepoints, program, triggers, allocations));
        Assert.Throws<ArgumentNullException>(() =>
            new CalleeArgumentRootingClassifier(program, null!, null, safepoints, program, triggers, allocations));
        Assert.Throws<ArgumentNullException>(() =>
            new CalleeArgumentRootingClassifier(program, program, null, null!, program, triggers, allocations));
        Assert.Throws<ArgumentNullException>(() =>
            new CalleeArgumentRootingClassifier(program, program, null, safepoints, null!, triggers, allocations));
        Assert.Throws<ArgumentNullException>(() =>
            new CalleeArgumentRootingClassifier(program, program, null, safepoints, program, null!, allocations));
        Assert.Throws<ArgumentNullException>(() =>
            new CalleeArgumentRootingClassifier(program, program, null, safepoints, program, triggers, null!));
    }

    // Unless what it addresses is in a frame.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ManagedAddressArgumentRemainsRootedAfterLastExplicitUse(bool isInFrame)
    {
        var argument = new RootSource(RootSourceKind.ManagedAddressArgument, 0);
        var program = new FakeProgram();
        var reference = CliTypeIdentity.Primitive(
            "object", CliValueKind.ManagedReference, isValueType: false);
        var method = Method(EntryKey) with
        {
            Signature = MethodSignatureModel.Create(
                CliTypeIdentity.Primitive("void", CliValueKind.Void),
                CliTypeIdentity.ManagedByReference(reference)),
        };
        var structured = StructuredWithLocals(
            program,
            method,
            [],
            2,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.LoadNull),
            I(2, CilOperation.StoreObject, new CilOperand.TypeIdentity(reference)),
            I(3, CilOperation.LoadNull),
            I(4, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(5, CilOperation.Return));

        var map = CreateAnalyzer(program, EmptyValueLayouts.Instance, new Frame(isInFrame ? argument : null)).Analyze(new RootMapAnalysisRequest(
            structured,
            Lookups.Of(new HashSet<EntityKey> { AllocatorKey }),
            Lookups.Of(new HashSet<string>())));

        var roots = map.Safepoints[4].Roots;
        Assert.Equal(!isInFrame, roots.Contains(argument));
        Assert.DoesNotContain(roots, root => root.IsIndirect);
    }

    // A span, a ref struct or a callee can hold the address of a local or an
    // argument long after the storage itself is last loaded, so what the
    // storage references stays rooted at each safepoint the address reaches.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddressTakenStorageStaysRootedWhereItsAddressReaches(bool argument)
    {
        var program = new FakeProgram();
        var definition = Method(EntryKey, parameters: argument ? [CliValueKind.ValueType] : []) with
        {
            Signature = argument
                ? MethodSignatureModel.Create(CliTypeIdentity.Primitive("void", CliValueKind.Void), PairType)
                : MethodSignatureModel.Create(CliTypeIdentity.Primitive("void", CliValueKind.Void)),
        };
        var map = AnalyzeExposure(program, definition, [],
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(2, argument ? CilOperation.LoadArgumentAddress : CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.LoadNull),
            I(5, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(6, CilOperation.Return));

        var lane = new RootSource(argument ? RootSourceKind.Argument : RootSourceKind.Local, 0, 4);
        Assert.Contains(lane, map.Safepoints[5].Roots);
    }

    // A pinned local keeps what it holds alive though the code reads it only
    // once, to take an address, before the safepoint; an unpinned one does not.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PinnedLocalsStayRootedAtEverySafepoint(bool pinned)
    {
        var program = new FakeProgram();
        var reference = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
        var definition = Method(EntryKey);
        var body = new CilMethodBody(definition, 1, [CliValueKind.ManagedReference],
        [
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.LoadNull),
            I(5, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(6, CilOperation.Return),
        ])
        {
            MethodInstance = DirectInstance(program, definition),
            LocalSignatureTypes = [reference],
            PinnedLocals = pinned ? [0] : [],
        };
        var structured = CreateStructuredMethod(new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(CreateGraphBuilder().Build(body)));

        var map = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured, Lookups.Of(new HashSet<EntityKey> { AllocatorKey }), Lookups.Of(new HashSet<string>())));

        Assert.Equal(pinned, map.Safepoints[5].Roots.Contains(new RootSource(RootSourceKind.Local, 0)));
    }

    // The address reaches a loop's earlier safepoints again.
    [Fact]
    public void AddressTakenStorageStaysRootedAroundALoop()
    {
        var program = new FakeProgram();
        var map = AnalyzeExposure(program, Method(EntryKey), [],
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.Branch, new CilOperand.BranchTarget(0)));

        Assert.Contains(new RootSource(RootSourceKind.Local, 0, 4), map.Safepoints[1].Roots);
    }

    // An address taken in a protected region reaches its handler.
    [Fact]
    public void AddressTakenStorageStaysRootedInAHandler()
    {
        var program = new FakeProgram();
        var map = AnalyzeExposure(program, Method(EntryKey),
            [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 4, 4, 4, TypeKey, null)],
            I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Call, new CilOperand.Entity(LeafKey)),
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(4, CilOperation.Pop),
            I(5, CilOperation.LoadNull),
            I(6, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(8, CilOperation.Return));

        Assert.Contains(new RootSource(RootSourceKind.Local, 0, 4), map.Safepoints[6].Roots);
    }

    // A call that cannot allocate, in a protected block, collects only while what it throws travels to the handler: of
    // the locals live after it, it defers the one only the normal path reads and keeps the one the handler reads. A call
    // that can collect defers nothing, in the block or in the handler.
    [Fact]
    public void AThrowOnlyPointDefersWhatOnlyItsNormalPathReads()
    {
        var program = new FakeProgram();
        var reference = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
        var definition = Method(EntryKey);
        var body = new CilMethodBody(definition, 1, [CliValueKind.ManagedReference, CliValueKind.ManagedReference],
        [
            I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
            I(1, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(2, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(4, CilOperation.Pop),
            I(5, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(6, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(8, CilOperation.Return),
        ])
        {
            MethodInstance = DirectInstance(program, definition),
            LocalSignatureTypes = [reference, reference],
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 4, 4, 4, TypeKey, null)],
        };
        var structured = CreateStructuredMethod(new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(CreateGraphBuilder().Build(body)));

        var map = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured, Lookups.Of(new HashSet<EntityKey> { AllocatorKey }), Lookups.Of(new HashSet<string>())));

        var normal = new RootSource(RootSourceKind.Local, 0);
        var handled = new RootSource(RootSourceKind.Local, 1);
        Assert.Contains(normal, map.Safepoints[0].Roots);
        Assert.Contains(handled, map.Safepoints[0].Roots);
        Assert.Equal([normal], map.Safepoints[0].Deferrable);
        Assert.Empty(map.Safepoints[2].Deferrable);
        Assert.Empty(map.Safepoints[6].Deferrable);
    }

    // A method whose only local is a pair, and whose argument, if any, is one.
    private static MethodRootMap AnalyzeExposure(
        FakeProgram program,
        MethodDefinitionModel definition,
        ImmutableArray<CilExceptionRegion> regions,
        params CilInstruction[] instructions)
    {
        var body = new CilMethodBody(definition, 1, [CliValueKind.ValueType], [.. instructions])
        {
            MethodInstance = DirectInstance(program, definition),
            LocalSignatureTypes = [PairType],
            ExceptionRegions = regions,
        };
        var structured = CreateStructuredMethod(new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(CreateGraphBuilder().Build(body)));
        return CreateAnalyzer(program, new FakeLayouts(PairType)).Analyze(new RootMapAnalysisRequest(
            structured, Lookups.Of(new HashSet<EntityKey> { AllocatorKey }), Lookups.Of(new HashSet<string>())));
    }

    [Fact]
    public void RootMapOmitsMethodsWithoutSafepointsAndValidatesArguments()
    {
        var program = new FakeProgram();
        var analyzer = CreateAnalyzer(program);
        var leaf = Structured(program, Method(LeafKey), I(0, CilOperation.Return));

        var result = analyzer.Analyze(new RootMapAnalysisRequest(
            leaf,
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>())));

        Assert.Empty(result.Safepoints);
        Assert.Empty(result.Slots);
        var continuations = new StackStorageContinuationAnalyzerFactory().Create();
        var anchors = new StackStorageAnchorPlanner(continuations, new ExceptionalTransferClassifier());
        var storage = new StackStorageTypeAnalyzer(program, program, program, EmptyValueLayouts.Instance, continuations, new ExceptionalTransferClassifier());
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(null!, storage, continuations, anchors, CreateRootDecisions(program), CreateCalleeArguments(program), new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, null!, continuations,
                anchors, CreateRootDecisions(program), CreateCalleeArguments(program), new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, null!,
                anchors, CreateRootDecisions(program), CreateCalleeArguments(program), new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, continuations, null!,
                CreateRootDecisions(program), CreateCalleeArguments(program), new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, continuations, anchors, null!,
                CreateCalleeArguments(program), new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, continuations, anchors,
                CreateRootDecisions(program), null!, new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, continuations,
                anchors, CreateRootDecisions(program), CreateCalleeArguments(program), null!, new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, continuations,
                anchors, CreateRootDecisions(program), CreateCalleeArguments(program), new RootSlotAllocator(), null!, new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, continuations,
                anchors, CreateRootDecisions(program), CreateCalleeArguments(program), new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), null!, new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, continuations,
                anchors, CreateRootDecisions(program), CreateCalleeArguments(program), new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), null!, new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, continuations,
                anchors, CreateRootDecisions(program), CreateCalleeArguments(program), new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), null!, new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, continuations,
                anchors, CreateRootDecisions(program), CreateCalleeArguments(program), new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), null!, new EveryConstructedObject()));
        Assert.Throws<ArgumentNullException>(() =>
            new RootMapAnalyzer(EmptyValueLayouts.Instance, storage, continuations,
                anchors, CreateRootDecisions(program), CreateCalleeArguments(program), new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), null!));
        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(null!));
        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(
            new RootMapAnalysisRequest(
                null!,
                Lookups.Of(new HashSet<EntityKey>()),
                Lookups.Of(new HashSet<string>()))));
        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(
            new RootMapAnalysisRequest(leaf, null!, Lookups.Of(new HashSet<string>()))));
        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(
            new RootMapAnalysisRequest(leaf, Lookups.Of(new HashSet<EntityKey>()), null!)));
    }

    [Fact]
    public void RootDecisionClassifierProvidesOneDirectDecisionContract()
    {
        var program = new FakeProgram();
        var method = Structured(program, Method(LeafKey), I(0, CilOperation.Return));
        var block = Assert.Single(method.ControlFlow.Graph.Blocks);
#pragma warning disable CA1859 // Contract test deliberately dispatches through capability interfaces.
        IRootDecisionClassifier classifier = new RootDecisionClassifier(
            program,
            program,
            program,
            null,
            new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program));
        IRootDecisionClassifierFactory factory = new RootDecisionClassifierFactory(
            new RuntimeAllocationSafepointClassifier());
#pragma warning restore CA1859

        Assert.True(classifier.Decide(new(
            method,
            block.Index,
            I(0, CilOperation.CallIndirect),
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()))));
        Assert.False(classifier.Decide(new(
            method,
            block.Index,
            I(0, CilOperation.Nop),
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()))));
        Assert.False(classifier.Decide(new(
            method,
            block.Index,
            I(0, CilOperation.Call),
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()))));
        Assert.False(classifier.Decide(new(
            method,
            block.Index,
            I(0, CilOperation.LoadStaticField),
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()))));
        Assert.True(classifier.Decide(new(
            method,
            block.Index,
            I(0, CilOperation.Call, new CilOperand.Entity(JSImportKey)),
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()))));
        Assert.IsAssignableFrom<IRootDecisionClassifier>(factory.Create(
            program,
            program,
            program,
            Lookups.NoEntries<string, DispatchCallSiteModel>(), program));
        Assert.Throws<ArgumentNullException>(() => classifier.Decide(null!));
        Assert.Throws<ArgumentNullException>(() => classifier.Decide(new(
            null!, block.Index, I(0, CilOperation.Nop),
            Lookups.Of(new HashSet<EntityKey>()), Lookups.Of(new HashSet<string>()))));
        Assert.Throws<ArgumentNullException>(() => classifier.Decide(new(
            method, block.Index, null!, Lookups.Of(new HashSet<EntityKey>()), Lookups.Of(new HashSet<string>()))));
        Assert.Throws<ArgumentNullException>(() => classifier.Decide(new(
            method, block.Index, I(0, CilOperation.Nop), null!, Lookups.Of(new HashSet<string>()))));
        Assert.Throws<ArgumentNullException>(() => classifier.Decide(new(
            method, block.Index, I(0, CilOperation.Nop), Lookups.Of(new HashSet<EntityKey>()), null!)));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(
                null!, program, program, null,
                new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(
                program, null!, program, null,
                new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(
                program, program, null!, null,
                new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(program, program, program, null, null!, program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(program, program, program, null,
                new RuntimeAllocationSafepointClassifier(), null!, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(program, program, program, null,
                new RuntimeAllocationSafepointClassifier(), program,
                Triggers(program), null!, InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifierFactory(null!));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(program, program, program, null,
                new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), null!, new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(program, program, program, null,
                new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), null!, new ExceptionalTransferClassifier(), CollectingTargets(program)));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(program, program, program, null,
                new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), null!, CollectingTargets(program)));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(program, program, program, null,
                new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), null!));
        Assert.Throws<ArgumentNullException>(() =>
            new RootDecisionClassifier(program, program, program, null,
                new RuntimeAllocationSafepointClassifier(), program, null!,
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));
    }

    [Fact]
    public void RootDecisionClassifierUsesRuntimeSafepointsForEveryCallOperandShape()
    {
        var program = new FakeProgram();
        var runtimeSafepoints = new AlwaysRuntimeSafepointClassifier();
        var method = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.Return));
        var block = Assert.Single(method.ControlFlow.Graph.Blocks);
        var classifier = new RootDecisionClassifier(
            program,
            program,
            program,
            null,
            runtimeSafepoints, program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), new CollectingTargetClassifier(runtimeSafepoints, Triggers(program), InitializerAllocations(program)));

        Assert.True(classifier.Decide(new(
            method,
            block.Index,
            I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()))));
        Assert.True(classifier.Decide(new(
            method,
            block.Index,
            I(0, CilOperation.Call, new CilOperand.MethodInstance(
                Instance(program.GetMethod(LeafKey),
                    CliTypeIdentity.Named(Assembly, "Roots", "Object", false)))),
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()))));
        Assert.Equal(1, runtimeSafepoints.DefinitionCalls);
        Assert.Equal(1, runtimeSafepoints.InstanceCalls);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RootDecisionsPreserveDispatchAndDirectStaticFieldAllocationContracts(
        bool constructed, bool allocates)
    {
        var program = new FakeProgram();
        var caller = Structured(program, Method(EntryKey), I(0, CilOperation.Return));
        var owner = CliTypeIdentity.Named(Assembly, "Roots", "Object", false);
        if (constructed)
            owner = CliTypeIdentity.GenericInstantiation(owner,
                [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
        var target = Instance(program.GetMethod(LeafKey), owner);
        var key = caller.Method.CanonicalName + "@00000000";
        var dispatch = new Dictionary<string, DispatchCallSiteModel>
        {
            [key] = new(caller.Method.CanonicalName, 0, target,
                [new DispatchTargetModel(owner, target)]),
        };
        var classifier = Assert.IsAssignableFrom<IRootDecisionClassifier>(
            new RootDecisionClassifier(
                program,
                program,
                program,
                Lookups.Of(dispatch),
                new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program)));
        var methods = new HashSet<EntityKey>();
        var instances = new HashSet<string>();
        if (allocates)
        {
            if (constructed) instances.Add(target.CanonicalName);
            else methods.Add(LeafKey);
            methods.Add(StaticInitializerKey);
        }

        Assert.Equal(allocates, classifier.Decide(new(caller, 0,
            I(0, CilOperation.Call, new CilOperand.MethodInstance(target)), Lookups.Of(methods), Lookups.Of(instances))));
        Assert.Equal(allocates, classifier.Decide(new(caller, 0,
            I(1, CilOperation.LoadStaticField, new CilOperand.Entity(StaticFieldKey)), Lookups.Of(methods), Lookups.Of(instances))));
        Assert.False(classifier.Decide(new(caller, 0,
            I(1, CilOperation.LoadStaticField, new CilOperand.Entity(UninitializedStaticFieldKey)), Lookups.Of(methods), Lookups.Of(instances))));
    }

    // In a protected block a static field access is a decision point only where it may run its type's initializer,
    // the one thing it can throw from, and there even when that initializer is not known to allocate (one may throw a
    // cached exception): a runtime-async method's body is one protected block, whose result-slot and request accesses
    // need no roots. Outside a protected block only an allocating initializer makes the access one.
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void AStaticAccessInAProtectedBlockDecidesOnlyWhereItMayRunAnInitializer(
        bool inProtectedBlock, bool hasInitializer, bool expected)
    {
        var program = new FakeProgram();
        var body = new CilMethodBody(Method(EntryKey), 1, [], [
            I(0, CilOperation.LoadStaticField, new CilOperand.Entity(UninitializedStaticFieldKey)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            I(5, CilOperation.Return),
        ])
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 3, 3, 2, TypeKey, null)],
        };
        var graph = CreateGraphBuilder().Build(body);
        var structured = CreateStructuredMethod(new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(graph));
        var block = Assert.Single(graph.Blocks, candidate => candidate.StartOffset == (inProtectedBlock ? 0 : 5)).Index;
        Assert.Equal(inProtectedBlock, !graph.ExceptionalSuccessors[block].IsEmpty);
        var classifier = new RootDecisionClassifier(program, program, program, null,
            new RuntimeAllocationSafepointClassifier(), program,
            Triggers(program),
            StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program));
        var field = new CilOperand.Entity(hasInitializer ? StaticFieldKey : UninitializedStaticFieldKey);
        var none = Lookups.Of(new HashSet<EntityKey>());
        var noInstances = Lookups.Of(new HashSet<string>());

        foreach (var operation in new[]
                 {
                     CilOperation.LoadStaticField, CilOperation.LoadStaticFieldAddress, CilOperation.StoreStaticField,
                 })
        {
            Assert.Equal(expected, ((IRootDecisionClassifier)classifier).Decide(
                new(structured, block, I(0, operation, field), none, noInstances)));
        }
    }

    // A precise type initializes before its constructors run, so an instance
    // method of that type reads its own static field without an initialization
    // check, and the read is no safepoint even when the initializer allocates.
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, true, true)]
    public void OwnStaticFieldOfAPreciseInstanceMethodIsNoSafepoint(
        bool isStatic, bool beforeFieldInit, bool otherInstantiation, bool expected)
    {
        var program = new FakeProgram(beforeFieldInit: beforeFieldInit);
        var generic = CliTypeIdentity.Named(Assembly, "Roots", "Cache`1", false);
        var owner = CliTypeIdentity.GenericInstantiation(generic, [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
        var fieldOwner = otherInstantiation
            ? CliTypeIdentity.GenericInstantiation(generic, [CliTypeIdentity.Primitive("i8", CliValueKind.I8)])
            : owner;
        var accessor = Instance(new MethodDefinitionModel(Key(0x0600000e), GenericTypeKey, "Read", isStatic,
            MethodSignatureModel.Create(CliValueKind.Void), 1), owner);
        var field = new FieldInstanceModel(program.GetField(StaticFieldKey), fieldOwner,
            CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false));
        var read = I(0, CilOperation.LoadStaticField, new CilOperand.FieldInstance(field));
        var caller = StructuredInstance(program, accessor, read, I(1, CilOperation.Pop), I(2, CilOperation.Return));
        var classifier = new RootDecisionClassifier(program, program, program, null,
            new RuntimeAllocationSafepointClassifier(), program,
            Triggers(program),
            StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program));
        var instances = new HashSet<string> { $"{fieldOwner.CanonicalName}::0x{StaticInitializerKey.MetadataToken:x8}" };

        Assert.Equal(expected, ((IRootDecisionClassifier)classifier).Decide(
            new(caller, 0, read, Lookups.Of(new HashSet<EntityKey>()), Lookups.Of(instances))));
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(0, false, true)]
    [InlineData(0, true, false)]
    [InlineData(0, true, true)]
    [InlineData(1, false, false)]
    [InlineData(1, false, true)]
    [InlineData(1, true, false)]
    [InlineData(1, true, true)]
    [InlineData(2, false, false)]
    [InlineData(2, false, true)]
    [InlineData(2, true, false)]
    [InlineData(2, true, true)]
    public void AccessorBodiesPublishRootsOnlyWhenTheirManagedCallCanAllocate(int shape, bool accessor, bool allocates)
    {
        var program = new FakeProgram(externalAccessor: accessor);
        var caller = Structured(program, Method(EntryKey), I(0, CilOperation.Return));
        var owner = CliTypeIdentity.Named(Assembly, "Roots", "Object", false);
        if (shape == 2)
            owner = CliTypeIdentity.GenericInstantiation(owner, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);
        var target = Instance(program.GetMethod(ExternalKey), owner);
        var methods = new HashSet<EntityKey>();
        var instances = new HashSet<string>();
        if (allocates)
        {
            if (shape == 2) instances.Add(target.CanonicalName);
            else methods.Add(ExternalKey);
        }
        CilOperand operand = shape == 0 ? new CilOperand.Entity(ExternalKey) : new CilOperand.MethodInstance(target);

        Assert.False(target.Definition.HasBody);
        Assert.Equal(accessor && allocates, CreateRootDecisions(program).Decide(new(caller, 0,
            I(0, CilOperation.Call, operand), Lookups.Of(methods), Lookups.Of(instances))));
    }

    [Fact]
    public void RootMapPublishesManagedAddressesAcrossAllocatingCalls()
    {
        var program = new FakeProgram();
        var method = Method(EntryKey, parameters: [CliValueKind.ManagedAddress]);
        var structured = StructuredWithLocals(
            program,
            method,
            [CliValueKind.ManagedAddress],
            1,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.LoadNull),
            I(3, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(4, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(5, CilOperation.Pop),
            I(6, CilOperation.Return));

        var map = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured,
            Lookups.Of(new HashSet<EntityKey> { AllocatorKey }),
            Lookups.Of(new HashSet<string>())));

        var safepoint = map.Safepoints[3];
        Assert.Contains(
            new RootSource(RootSourceKind.ManagedAddressLocal, 0),
            safepoint.Roots);
        // The allocator roots the null it takes.
        Assert.DoesNotContain(
            new RootSource(RootSourceKind.EvaluationStack, 0),
            safepoint.Roots);
        Assert.Contains(
            new RootSource(RootSourceKind.ManagedAddressArgument, 0),
            safepoint.Roots);
        Assert.Equal(2, map.SlotCount);
    }

    [Fact]
    public void RootMapRootsAManagedAddressArgumentButNotTheReferenceItAddresses()
    {
        var program = new FakeProgram();
        var reference = CliTypeIdentity.Primitive(
            "object", CliValueKind.ManagedReference, isValueType: false);
        var byReference = CliTypeIdentity.ManagedByReference(reference);
        var definition = Method(EntryKey, parameters: [CliValueKind.ManagedAddress]) with
        {
            Signature = new MethodSignatureModel(
                CliTypeIdentity.Primitive("void", CliValueKind.Void),
                [byReference]),
        };
        CilMethodBody body = new(
            definition,
            1,
            [],
            [
                I(0, CilOperation.LoadNull),
                I(1, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
                I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(3, CilOperation.Pop),
                I(4, CilOperation.Return),
            ]);
        var graph = CreateGraphBuilder().Build(body);
        var structured = CreateStructuredMethod(
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(graph));

        var map = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured,
            Lookups.Of(new HashSet<EntityKey> { AllocatorKey }),
            Lookups.Of(new HashSet<string>())));

        var roots = map.Safepoints[1].Roots;
        Assert.Contains(
            new RootSource(RootSourceKind.ManagedAddressArgument, 0),
            roots);
        Assert.DoesNotContain(roots, root => root.IsIndirect);
    }

    [Fact]
    public void RootMapRootsAManagedAddressArgumentButNotTheValueItAddresses()
    {
        var program = new FakeProgram();
        var definition = Method(EntryKey, parameters: [CliValueKind.ManagedAddress]) with
        {
            Signature = MethodSignatureModel.Create(
                CliTypeIdentity.Primitive("void", CliValueKind.Void),
                CliTypeIdentity.ManagedByReference(PairType)),
        };
        CilMethodBody body = new(
            definition,
            1,
            [],
            [
                I(0, CilOperation.LoadNull),
                I(1, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
                I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(3, CilOperation.Pop),
                I(4, CilOperation.Return),
            ]);
        var graph = CreateGraphBuilder().Build(body);
        var structured = CreateStructuredMethod(
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(graph));

        var map = CreateAnalyzer(program, new FakeLayouts(PairType)).Analyze(
            new RootMapAnalysisRequest(
                structured,
                Lookups.Of(new HashSet<EntityKey> { AllocatorKey }),
                Lookups.Of(new HashSet<string>())));

        var roots = map.Safepoints[1].Roots;
        Assert.Contains(
            new RootSource(RootSourceKind.ManagedAddressArgument, 0),
            roots);
        Assert.DoesNotContain(roots, root => root.IsIndirect);
    }

    // A value type's instance method takes its receiver by reference: a receiver live across a
    // safepoint is that byref, not a copy of the value whose reference fields the method publishes.
    [Fact]
    public void RootMapRootsAValueTypeReceiverAsTheByrefItIs()
    {
        var program = new FakeProgram();
        var method = Instance(Method(LeafKey, isStatic: false) with { DeclaringType = ValueTypeKey }, PairType);
        var body = StructuredInstance(
            program,
            method,
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Call, new CilOperand.Entity(AllocatorKey)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.Call, new CilOperand.Entity(AddressCallKey)),
            I(4, CilOperation.Return));

        var map = CreateAnalyzer(program, new FakeLayouts(PairType)).Analyze(
            new RootMapAnalysisRequest(
                body,
                Lookups.Of(new HashSet<EntityKey> { AllocatorKey }),
                Lookups.Of(new HashSet<string>())));

        var roots = Assert.Single(map.Safepoints).Value.Roots;
        Assert.Contains(new RootSource(RootSourceKind.ManagedAddressArgument, 0), roots);
        Assert.DoesNotContain(roots, root => root.Kind == RootSourceKind.Argument);
        Assert.DoesNotContain(roots, root => root.IsIndirect);
    }

    [Fact]
    public void RootMapDoesNotFrameANonAllocatingCallThatCannotResumeLocally()
    {
        var program = new FakeProgram();
        var analyzer = CreateAnalyzer(program);
        var caller = Structured(
            program,
            Method(LeafKey),
            I(0, CilOperation.Nop, new CilOperand.Index(0)),
            I(1, CilOperation.Call, new CilOperand.Entity(ExternalKey)),
            I(2, CilOperation.Return));

        Assert.Empty(analyzer.Analyze(new RootMapAnalysisRequest(
            caller,
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()))).Safepoints);
        Assert.Empty(analyzer.Analyze(new RootMapAnalysisRequest(
            caller,
            Lookups.Of(new HashSet<EntityKey> { ExternalKey }),
            Lookups.Of(new HashSet<string>()))).Safepoints);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CompareExchangePublishesHandlerRootsOnlyWhenProtected(int handlerKind)
    {
        var program = new FakeProgram();
        var reference = CliTypeIdentity.Named(Assembly, "Roots", "Object", false);
        var handlerOffset = handlerKind == 2 ? 11 : 8;
        var returnOffset = handlerOffset + 4;
        var instructions = new List<CilInstruction>
        {
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(1)),
            I(3, CilOperation.LoadNull),
            I(4, CilOperation.LoadNull),
            I(5, CilOperation.CompareExchange, new CilOperand.TypeIdentity(reference)),
            I(6, CilOperation.Pop),
        };
        if (handlerKind == 0)
        {
            instructions.Add(I(7, CilOperation.Return));
        }
        else
        {
            instructions.Add(I(7, CilOperation.Leave, new CilOperand.BranchTarget(returnOffset)));
            if (handlerKind == 2)
            {
                instructions.AddRange([
                    I(8, CilOperation.Pop),
                    I(9, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                    I(10, CilOperation.EndFilter),
                ]);
            }
            instructions.AddRange([
                I(handlerOffset, CilOperation.Pop),
                I(handlerOffset + 1, CilOperation.LoadLocal, new CilOperand.Index(0)),
                I(handlerOffset + 2, CilOperation.Pop),
                I(handlerOffset + 3, CilOperation.Leave, new CilOperand.BranchTarget(returnOffset)),
                I(returnOffset, CilOperation.Return),
            ]);
        }
        var body = new CilMethodBody(
            Method(EntryKey, parameters: [CliValueKind.ManagedReference]),
            3,
            [CliValueKind.ManagedReference, CliValueKind.ManagedReference],
            [.. instructions])
        {
            ExceptionRegions = handlerKind == 0 ? [] :
            [
                new CilExceptionRegion(
                    handlerKind == 2 ? CilExceptionRegionKind.Filter : CilExceptionRegionKind.Catch,
                    2, 6, handlerOffset, 4,
                    handlerKind == 1 ? TypeKey : null,
                    handlerKind == 2 ? 8 : null),
            ],
        };
        var graph = CreateGraphBuilder().Build(body);
        var structured = CreateStructuredMethod(new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(graph));

        var roots = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured, Lookups.Of(new HashSet<EntityKey>()), Lookups.Of(new HashSet<string>())));

        if (handlerKind == 0)
        {
            Assert.Empty(roots.Safepoints);
        }
        else
        {
            Assert.Contains(new RootSource(RootSourceKind.Local, 0), roots.Safepoints[5].Roots);
            var protectedBlock = Assert.Single(graph.Blocks,
                block => block.Instructions.Any(instruction => instruction.Offset == 5));
            var successor = Assert.Single(graph.ExceptionalSuccessors[protectedBlock.Index]);
            Assert.Equal(8, graph.Blocks[successor].StartOffset);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FilterCollectionsRetainAcceptedSiblingAndOuterHandlerValues(int filterResult)
    {
        var program = new FakeProgram();
        var reference = CliTypeIdentity.Named(Assembly, "Roots", "Object", false);
        var body = new CilMethodBody(
            Method(EntryKey, parameters:
            [
                CliValueKind.ManagedReference, CliValueKind.ManagedReference,
                CliValueKind.ManagedReference, CliValueKind.ManagedReference,
            ]),
            3,
            [
                CliValueKind.ManagedReference, CliValueKind.ManagedReference,
                CliValueKind.ManagedReference, CliValueKind.ManagedReference,
                CliValueKind.ManagedReference,
            ],
            [
                I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
                I(2, CilOperation.LoadArgument, new CilOperand.Index(1)),
                I(3, CilOperation.StoreLocal, new CilOperand.Index(1)),
                I(4, CilOperation.LoadArgument, new CilOperand.Index(2)),
                I(5, CilOperation.StoreLocal, new CilOperand.Index(2)),
                I(6, CilOperation.LoadArgument, new CilOperand.Index(3)),
                I(7, CilOperation.StoreLocal, new CilOperand.Index(3)),
                I(8, CilOperation.LoadLocalAddress, new CilOperand.Index(4)),
                I(9, CilOperation.LoadNull),
                I(10, CilOperation.LoadNull),
                I(11, CilOperation.CompareExchange, new CilOperand.TypeIdentity(reference)),
                I(12, CilOperation.Pop),
                I(13, CilOperation.Leave, new CilOperand.BranchTarget(36)),
                I(14, CilOperation.Pop),
                I(15, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(16, CilOperation.LoadInt32, new CilOperand.ConstantI4(filterResult)),
                I(17, CilOperation.EndFilter),
                I(18, CilOperation.Pop),
                I(19, CilOperation.LoadLocal, new CilOperand.Index(0)),
                I(20, CilOperation.Pop),
                I(21, CilOperation.Leave, new CilOperand.BranchTarget(36)),
                I(22, CilOperation.Pop),
                I(23, CilOperation.LoadLocal, new CilOperand.Index(1)),
                I(24, CilOperation.Pop),
                I(25, CilOperation.Leave, new CilOperand.BranchTarget(36)),
                I(26, CilOperation.Pop),
                I(27, CilOperation.LoadLocal, new CilOperand.Index(2)),
                I(28, CilOperation.Pop),
                I(29, CilOperation.Leave, new CilOperand.BranchTarget(36)),
                I(30, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(31, CilOperation.Leave, new CilOperand.BranchTarget(36)),
                I(32, CilOperation.Pop),
                I(33, CilOperation.LoadLocal, new CilOperand.Index(3)),
                I(34, CilOperation.Pop),
                I(35, CilOperation.Leave, new CilOperand.BranchTarget(36)),
                I(36, CilOperation.Return),
            ])
        {
            ExceptionRegions =
            [
                new(CilExceptionRegionKind.Filter, 8, 6, 18, 4, null, 14),
                new(CilExceptionRegionKind.Catch, 8, 6, 22, 4, TypeKey, null),
                new(CilExceptionRegionKind.Catch, 8, 18, 26, 4, TypeKey, null),
                new(CilExceptionRegionKind.Catch, 30, 2, 32, 4, TypeKey, null),
            ],
        };
        var structured = CreateStructuredMethod(new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(CreateGraphBuilder().Build(body)));

        var roots = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured, Lookups.Of(new HashSet<EntityKey> { LeafKey }), Lookups.Of(new HashSet<string>())));

        foreach (var offset in new[] { 11, 15 })
        {
            for (var local = 0; local < 3; local++)
            {
                Assert.Contains(new RootSource(RootSourceKind.Local, local), roots.Safepoints[offset].Roots);
            }
            Assert.DoesNotContain(new RootSource(RootSourceKind.Local, 3), roots.Safepoints[offset].Roots);
        }
    }

    [Fact]
    public void ThrowingFilterCallPreservesTheValueBeforeALaterOverwrite()
    {
        var program = new FakeProgram();
        var reference = CliTypeIdentity.Named(Assembly, "Roots", "Object", false);
        var body = new CilMethodBody(
            Method(EntryKey, parameters: [CliValueKind.ManagedReference]),
            3,
            [CliValueKind.ManagedReference, CliValueKind.ManagedReference],
            [
                I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
                I(2, CilOperation.LoadLocalAddress, new CilOperand.Index(1)),
                I(3, CilOperation.LoadNull),
                I(4, CilOperation.LoadNull),
                I(5, CilOperation.CompareExchange, new CilOperand.TypeIdentity(reference)),
                I(6, CilOperation.Pop),
                I(7, CilOperation.Leave, new CilOperand.BranchTarget(20)),
                I(8, CilOperation.Pop),
                I(9, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(10, CilOperation.LoadNull),
                I(11, CilOperation.StoreLocal, new CilOperand.Index(0)),
                I(12, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                I(13, CilOperation.EndFilter),
                I(14, CilOperation.Pop),
                I(15, CilOperation.Leave, new CilOperand.BranchTarget(20)),
                I(16, CilOperation.Pop),
                I(17, CilOperation.LoadLocal, new CilOperand.Index(0)),
                I(18, CilOperation.Pop),
                I(19, CilOperation.Leave, new CilOperand.BranchTarget(20)),
                I(20, CilOperation.Return),
            ])
        {
            ExceptionRegions =
            [
                new(CilExceptionRegionKind.Filter, 2, 6, 14, 2, null, 8),
                new(CilExceptionRegionKind.Catch, 2, 6, 16, 4, TypeKey, null),
            ],
        };
        var structured = CreateStructuredMethod(new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(CreateGraphBuilder().Build(body)));

        var roots = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured, Lookups.Of(new HashSet<EntityKey> { LeafKey }), Lookups.Of(new HashSet<string>())));

        Assert.Contains(new RootSource(RootSourceKind.Local, 0), roots.Safepoints[9].Roots);
    }

    [Fact]
    public void RootMapIncludesReferencesUsedOnlyByAnExceptionalSuccessor()
    {
        var program = new FakeProgram();
        var method = Method(
            EntryKey,
            parameters: [CliValueKind.ManagedReference]);
        var body = new CilMethodBody(
            method,
            1,
            [CliValueKind.ManagedReference],
            [
                I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
                I(2, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(3, CilOperation.Leave, new CilOperand.BranchTarget(8)),
                I(4, CilOperation.Pop),
                I(5, CilOperation.LoadLocal, new CilOperand.Index(0)),
                I(6, CilOperation.Pop),
                I(7, CilOperation.Leave, new CilOperand.BranchTarget(8)),
                I(8, CilOperation.Return),
            ])
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(
                    CilExceptionRegionKind.Catch,
                    2,
                    2,
                    4,
                    4,
                    TypeKey,
                    null),
            ],
        };
        var structured = CreateStructuredMethod(
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(
                CreateGraphBuilder().Build(body)));

        var roots = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured,
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>())));

        Assert.Contains(
            new RootSource(RootSourceKind.Local, 0),
            roots.Safepoints[2].Roots);
    }

    [Fact]
    public void RootMapIncludesFilterSuccessorsWhenCallsMayThrow()
    {
        var program = new FakeProgram();
        var method = Method(EntryKey, parameters: [CliValueKind.ManagedReference]);
        var body = new CilMethodBody(
            method,
            2,
            [CliValueKind.ManagedReference],
            [
                I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
                I(3, CilOperation.Call, new CilOperand.Entity(LeafKey)),
                I(4, CilOperation.Leave, new CilOperand.BranchTarget(12)),
                I(5, CilOperation.Pop),
                I(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                I(7, CilOperation.EndFilter),
                I(8, CilOperation.Pop),
                I(9, CilOperation.LoadLocal, new CilOperand.Index(0)),
                I(10, CilOperation.Pop),
                I(11, CilOperation.Leave, new CilOperand.BranchTarget(12)),
                I(12, CilOperation.Return),
            ])
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(
                    CilExceptionRegionKind.Filter,
                    3,
                    2,
                    8,
                    4,
                    null,
                    5),
            ],
        };
        var structured = CreateStructuredMethod(
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(
                CreateGraphBuilder().Build(body)));

        var roots = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            structured,
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>())));

        Assert.Contains(3, roots.Safepoints.Keys);
    }

    [Fact]
    public void RootMapPublishesReferencesEmbeddedInValueArgumentsAndBoxOperands()
    {
        var program = new FakeProgram();
        var pair = CliTypeIdentity.Named(
            Assembly, "Roots", "Pair", isValueType: true);
        var definition = Method(EntryKey) with
        {
            Signature = MethodSignatureModel.Create(
                CliTypeIdentity.Primitive("void", CliValueKind.Void), pair),
        };
        var instance = Instance(
            definition,
            CliTypeIdentity.Named(Assembly, "Roots", "Object", isValueType: false));
        var body = new CilMethodBody(
            definition,
            1,
            [],
            [
                I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(1, CilOperation.Box, new CilOperand.TypeIdentity(pair)),
                I(2, CilOperation.Pop),
                I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(4, CilOperation.Pop),
                I(5, CilOperation.Return),
            ])
        {
            MethodInstance = instance,
            LocalSignatureTypes = [],
        };
        var structured = CreateStructuredMethod(
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(
                CreateGraphBuilder().Build(body)));

        var rootMapAnalyzer = CreateAnalyzer(program, new FakeLayouts(pair));
        var map = rootMapAnalyzer.Analyze(new RootMapAnalysisRequest(
                structured,
                Lookups.Of(new HashSet<EntityKey>()),
                Lookups.Of(new HashSet<string>())));

        var safepoint = map.Safepoints[1];
        Assert.Contains(
            new RootSource(RootSourceKind.Argument, 0, 4), safepoint.Roots);
        Assert.Contains(
            new RootSource(RootSourceKind.EvaluationStack, 0, 4), safepoint.Roots);
    }

    // A value on the stack at a safepoint whose storage type the analysis could not resolve has no
    // roots of its own when its backing is covered or completely known; otherwise the method's
    // roots cannot be stated and compiling it fails.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void AnUnresolvedStackValueAtASafepointNeedsAKnownBacking(bool covered, bool complete, bool fails)
    {
        var program = new FakeProgram();
        var pair = CliTypeIdentity.Named(Assembly, "Roots", "Pair", isValueType: true);
        var definition = Method(EntryKey) with
        {
            Signature = MethodSignatureModel.Create(CliTypeIdentity.Primitive("void", CliValueKind.Void), pair),
        };
        var body = new CilMethodBody(
            definition,
            1,
            [],
            [
                I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(1, CilOperation.Box, new CilOperand.TypeIdentity(pair)),
                I(2, CilOperation.Pop),
                I(3, CilOperation.Return),
            ])
        {
            MethodInstance = Instance(definition, CliTypeIdentity.Named(Assembly, "Roots", "Object", isValueType: false)),
            LocalSignatureTypes = [],
        };
        var structured = CreateStructuredMethod(
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
                .Validate(CreateGraphBuilder().Build(body)));
        var storage = new FixedStackStorage(new StackStorageAnalysis(
            ImmutableDictionary<int, ImmutableArray<StackStorageType>>.Empty.Add(
                1, [new StackStorageType(null, covered) { CompleteBackingKnown = complete }]),
            ImmutableDictionary<int, StackStorageTransfer>.Empty));
        var analyzer = new RootMapAnalyzer(
            new FakeLayouts(pair),
            storage,
            new StackStorageContinuationAnalyzerFactory().Create(),
            new StackStorageAnchorPlanner(new StackStorageContinuationAnalyzerFactory().Create(), new ExceptionalTransferClassifier()),
            CreateRootDecisions(program),
            CreateCalleeArguments(program),
            new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject());
        var request = new RootMapAnalysisRequest(
            structured, Lookups.Of(new HashSet<EntityKey>()), Lookups.Of(new HashSet<string>()));

        if (fails)
        {
            Assert.Equal(DiagnosticCode.InvalidCil,
                Assert.Throws<CompilerException>(() => analyzer.Analyze(request)).Diagnostic.Code);
            return;
        }
        Assert.DoesNotContain(analyzer.Analyze(request).Safepoints[1].Roots,
            root => root.Kind == RootSourceKind.EvaluationStack);
    }

    private sealed class FixedStackStorage(StackStorageAnalysis analysis) : IStackStorageTypeAnalyzer
    {
        public StackStorageAnalysis Analyze(ManagedMethodBody method) => analysis;
    }

    [Fact]
    public void AllocationCapabilityCoversDirectStaticFieldsIndirectCallsAndLeafInstances()
    {
        var program = new FakeProgram();
        var declaringType = CliTypeIdentity.Named(
            Assembly, "Roots", "Cache", isValueType: false);
        var field = new FieldInstanceModel(
            program.GetField(StaticFieldKey),
            declaringType,
            CliTypeIdentity.Primitive(
                "object", CliValueKind.ManagedReference, isValueType: false));
        var constructor = Instance(
            Method(ConstructorKey, isStatic: false, name: ".ctor",
                parameters: [CliValueKind.I4]),
            declaringType);
        var leaf = Instance(Method(LeafKey), declaringType);
        var initializer = StructuredWithLocals(
            program,
            program.GetMethod(StaticInitializerKey),
            [],
            2,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Return));
        var caller = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.LoadStaticField, new CilOperand.FieldInstance(field)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.LoadStaticField, new CilOperand.Entity(UninitializedStaticFieldKey)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.LoadStaticField, new CilOperand.Entity(StaticFieldKey)),
            I(5, CilOperation.Pop),
            I(6, CilOperation.LoadFunction, new CilOperand.Entity(LeafKey)),
            I(7, CilOperation.CallIndirect, new CilOperand.CallSite(
                MethodSignatureModel.Create(CliValueKind.Void))),
            I(8, CilOperation.Call, new CilOperand.MethodInstance(leaf)),
            I(9, CilOperation.Return));
        var staticFieldCaller = Structured(
            program,
            Method(ExternalKey),
            I(0, CilOperation.LoadStaticField, new CilOperand.Entity(UninitializedStaticFieldKey)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.LoadStaticField, new CilOperand.Entity(StaticFieldKey)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.Return));

        var capabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                new Dictionary<EntityKey, StructuredMethod>
                {
                    [StaticInitializerKey] = initializer,
                    [EntryKey] = caller,
                    [ExternalKey] = staticFieldCaller,
                },
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(StaticInitializerKey, capabilities.Methods);
        Assert.Contains(EntryKey, capabilities.Methods);
    }

    // An instance method of a precise reference type finds its own type
    // initialized, so reading its own static field cannot run the allocating
    // initializer.
    [Fact]
    public void AllocationCapabilityIgnoresTheInitializerOfAnInstanceMethodsOwnType()
    {
        var program = new FakeProgram();
        var initializer = StructuredWithLocals(
            program,
            program.GetMethod(StaticInitializerKey),
            [],
            2,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Return));
        var reader = Structured(
            program,
            Method(EntryKey, isStatic: false) with { DeclaringType = GenericTypeKey },
            I(0, CilOperation.LoadStaticField, new CilOperand.Entity(StaticFieldKey)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Return));

        var capabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                new Dictionary<EntityKey, StructuredMethod>
                {
                    [StaticInitializerKey] = initializer,
                    [EntryKey] = reader,
                },
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(StaticInitializerKey, capabilities.Methods);
        Assert.DoesNotContain(EntryKey, capabilities.Methods);
    }

    [Fact]
    public void AllocationCapabilityUsesDefinitionIdentityForUninstantiatedConstructedMethods()
    {
        var program = new FakeProgram();
        var initializer = StructuredWithLocals(
            program,
            program.GetMethod(StaticInitializerKey),
            [],
            2,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Return));
        const string identity = "constructed-definition";

        var capabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                ImmutableDictionary<EntityKey, StructuredMethod>.Empty,
                new Dictionary<string, StructuredMethod> { [identity] = initializer },
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(identity, capabilities.ConstructedMethods);
    }

    [Fact]
    public void AllocationCapabilityCoversEntityMethodDispatchAndUninitializedFieldContracts()
    {
        var program = new FakeProgram();
        var leaf = Instance(Method(LeafKey),
            CliTypeIdentity.Named(Assembly, "Roots", "Object", isValueType: false));
        var field = new FieldInstanceModel(
            program.GetField(StaticFieldKey),
            CliTypeIdentity.Named(Assembly, "Roots", "Cache", isValueType: false),
            CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false));

        var fieldOnly = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.LoadStaticField, new CilOperand.FieldInstance(field)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.LoadStaticField, new CilOperand.Entity(StaticFieldKey)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.Call, new CilOperand.Entity(LeafKey)),
            I(5, CilOperation.Return));
        var fieldOnlyCapabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = fieldOnly },
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));
        Assert.DoesNotContain(EntryKey, fieldOnlyCapabilities.Methods);

        var imported = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.Call, new CilOperand.Entity(JSImportKey)),
            I(1, CilOperation.Return));
        var importedCapabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = imported },
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));
        Assert.Contains(EntryKey, importedCapabilities.Methods);

        var instanceCall = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.Call, new CilOperand.MethodInstance(leaf)),
            I(1, CilOperation.Return));
        var instanceCapabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = instanceCall },
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));
        Assert.DoesNotContain(EntryKey, instanceCapabilities.Methods);

        var importedInstance = Instance(
            program.GetMethod(JSImportKey),
            CliTypeIdentity.Named(Assembly, "Roots", "Object", isValueType: false));
        var importedInstanceBody = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.Call, new CilOperand.MethodInstance(importedInstance)),
            I(1, CilOperation.Return));
        var importedInstanceCapabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = importedInstanceBody },
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));
        Assert.Contains(EntryKey, importedInstanceCapabilities.Methods);

        var allocator = Instance(Method(AllocatorKey),
            CliTypeIdentity.Named(Assembly, "Roots", "Object", isValueType: false));
        var allocatorBody = StructuredInstance(
            program,
            allocator,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Return));
        var dispatchCaller = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
            I(1, CilOperation.Call, new CilOperand.Entity(LeafKey)),
            I(2, CilOperation.Return));
        var dispatchLeaf = Instance(Method(LeafKey), allocator.DeclaringType);
        var dispatchCallerIdentity = dispatchCaller.Method.CanonicalName;
        var dispatchSites = new Dictionary<string, DispatchCallSiteModel>
        {
            [$"{dispatchCallerIdentity}@00000000"] = new(
                dispatchCallerIdentity, 0, dispatchLeaf,
                [new DispatchTargetModel(allocator.DeclaringType, allocator)]),
            [$"{dispatchCallerIdentity}@00000001"] = new(
                dispatchCallerIdentity, 1, dispatchLeaf, []),
        };
        var dispatchCapabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = dispatchCaller },
                new Dictionary<string, StructuredMethod>
                {
                    [allocator.CanonicalName] = allocatorBody,
                },
                dispatchSites));
        Assert.Contains(EntryKey, dispatchCapabilities.Methods);
    }

    [Fact]
    public void AllocationCapabilityUsesCanonicalIdentityForDirectMethodInstances()
    {
        var program = new FakeProgram();
        var method = Instance(Method(EntryKey),
            CliTypeIdentity.Named(Assembly, "Roots", "Object", isValueType: false));
        var body = StructuredInstance(
            program,
            method,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Return));

        var capabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = body },
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(EntryKey, capabilities.Methods);
    }

    [Fact]
    public void AllocationCapabilityRecognizesAStaticFieldInitializerWithoutOtherAllocatingCalls()
    {
        var program = new FakeProgram();
        var field = new FieldInstanceModel(
            program.GetField(StaticFieldKey),
            CliTypeIdentity.Named(Assembly, "Roots", "Cache", isValueType: false),
            CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false));
        var initializer = Structured(
            program,
            new MethodDefinitionModel(
                StaticInitializerKey,
                GenericTypeKey,
                ".cctor",
                true,
                MethodSignatureModel.Create(CliValueKind.Void),
                1),
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Return));
        var caller = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.LoadStaticField, new CilOperand.FieldInstance(field)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Return));

        var capabilities = CreateAllocationAnalyzer(program).Analyze(
            new AllocationCapabilityAnalysisRequest(
                new Dictionary<EntityKey, StructuredMethod>
                {
                    [StaticInitializerKey] = initializer,
                    [EntryKey] = caller,
                },
                ImmutableDictionary<string, StructuredMethod>.Empty,
                ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        Assert.Contains(EntryKey, capabilities.Methods);
    }

    [Fact]
    public void RootMapCoversUninstantiatedInstanceSignaturesAndNonAllocatingConstructors()
    {
        var program = new FakeProgram();
        var instanceMethod = Method(
            LeafKey,
            isStatic: false,
            parameters: [CliValueKind.ManagedReference]);
        var instanceBody = Structured(
            program,
            instanceMethod,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Return));
        var constructorType = CliTypeIdentity.Named(
            Assembly, "Roots", "Value", isValueType: false);
        var constructor = Instance(
            Method(ConstructorKey, isStatic: false, name: ".ctor",
                parameters: [CliValueKind.I4]),
            constructorType);
        var allocationBody = StructuredWithLocals(
            program,
            Method(EntryKey),
            [],
            2,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Return));

        var map = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            allocationBody,
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>())));

        Assert.Empty(map.Safepoints[1].ConstructorCallRoots);
        var entityAllocationBody = StructuredWithLocals(
            program,
            Method(EntryKey),
            [],
            2,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.Entity(ConstructorKey)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Return));
        var entityMap = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            entityAllocationBody,
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>())));

        Assert.Empty(entityMap.Safepoints[1].ConstructorCallRoots);
        Assert.Empty(CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            instanceBody,
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()))).Safepoints);
    }

    // A struct's constructor runs on the frame's storage: no object is held in the allocation temporary while it runs.
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void OnlyAnObjectsConstructorCallRootsTheAllocationTemporary(bool isValueType, int roots)
    {
        var program = new FakeProgram();
        var constructor = Instance(
            Method(ConstructorKey, isStatic: false, name: ".ctor", parameters: [CliValueKind.I4]),
            CliTypeIdentity.Named(Assembly, "Roots", "Value", isValueType));
        var body = StructuredWithLocals(
            program,
            Method(EntryKey),
            [],
            2,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Return));

        var map = CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            body,
            Lookups.Of(new HashSet<EntityKey> { ConstructorKey }),
            Lookups.Of(new HashSet<string> { constructor.CanonicalName })));

        Assert.Empty(map.Safepoints[1].Roots);
        Assert.Equal(roots, map.Safepoints[1].ConstructorCallRoots.Length);
        Assert.Equal(roots, map.SlotCount);
    }

    [Fact]
    public void RootMapEvaluatesManagedAddressElementKinds()
    {
        var program = new FakeProgram();
        var value = CliTypeIdentity.Named(Assembly, "Roots", "Value", isValueType: true);
        var reference = CliTypeIdentity.Primitive(
            "object", CliValueKind.ManagedReference, isValueType: false);
        foreach (var element in new[] { value, reference })
        {
            var signature = MethodSignatureModel.Create(
                CliTypeIdentity.Primitive("void", CliValueKind.Void),
                CliTypeIdentity.ManagedByReference(element));
            var method = Method(EntryKey) with { Signature = signature };
            var body = Structured(
                program,
                method,
                I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(1, CilOperation.Pop),
                I(2, CilOperation.Return));

            Assert.Empty(CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
                body,
                Lookups.Of(new HashSet<EntityKey>()),
                Lookups.Of(new HashSet<string>()))).Safepoints);
        }
    }

    // A value argument's references stay visible through the storage the call reads it from, here the argument
    // itself: a callee that roots its parameters copies one it keeps across its own safepoints into its own frame, so
    // the call publishes no second root for them on the stack. A value-type receiver passed by address is a managed
    // address on the stack.
    [Fact]
    public void RootMapLeavesValueArgumentsToTheirStorageAndRootsValueTypeReceiversAtCalls()
    {
        var program = new FakeProgram();
        var method = Method(EntryKey) with
        {
            Signature = MethodSignatureModel.Create(
                CliTypeIdentity.Primitive("void", CliValueKind.Void), PairType),
        };
        var body = Structured(
            program,
            method,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.Call, new CilOperand.Entity(PairCallKey)),
            I(2, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            I(3, CilOperation.CallVirtual, new CilOperand.MethodInstance(
                Instance(
                    Method(PairVirtualKey, isStatic: false),
                    PairType))),
            I(4, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            I(5, CilOperation.CallVirtual, new CilOperand.Entity(PairVirtualKey)),
            I(6, CilOperation.LoadNull),
            I(7, CilOperation.CallVirtual, new CilOperand.Entity(ReferenceVirtualKey)),
            I(8, CilOperation.Return));

        var map = CreateAnalyzer(program, new FakeLayouts(PairType)).Analyze(
            new RootMapAnalysisRequest(
                body,
                Lookups.Of(new HashSet<EntityKey> { PairCallKey, PairVirtualKey, ReferenceVirtualKey }),
                Lookups.Of(new HashSet<string>())));

        Assert.Contains(
            new RootSource(RootSourceKind.Argument, 0, 4),
            map.Safepoints[1].Roots);
        Assert.DoesNotContain(
            new RootSource(RootSourceKind.EvaluationStack, 0, 4),
            map.Safepoints[1].Roots);
        Assert.Contains(
            new RootSource(RootSourceKind.ManagedAddressEvaluationStack, 0),
            map.Safepoints[3].Roots);
        Assert.DoesNotContain(
            new RootSource(RootSourceKind.EvaluationStack, 0, 4),
            map.Safepoints[3].Roots);
    }

    [Fact]
    public void RootMapRootsManagedAddressesOnTheEvaluationStackButNotWhatTheyAddress()
    {
        var program = new FakeProgram();
        var method = Method(EntryKey) with
        {
            Signature = MethodSignatureModel.Create(
                CliTypeIdentity.FromStackKind(CliValueKind.Void),
                CliTypeIdentity.ManagedByReference(PairType)),
        };
        var body = Structured(
            program,
            method,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.Call, new CilOperand.Entity(AddressCallKey)),
            I(2, CilOperation.Return));

        var map = CreateAnalyzer(program, new FakeLayouts(PairType)).Analyze(
            new RootMapAnalysisRequest(
                body,
                Lookups.Of(new HashSet<EntityKey> { AddressCallKey }),
                Lookups.Of(new HashSet<string>())));

        Assert.Contains(
            new RootSource(RootSourceKind.ManagedAddressEvaluationStack, 0),
            map.Safepoints[1].Roots);
        Assert.DoesNotContain(map.Safepoints[1].Roots, root => root.IsIndirect);
    }

    [Fact]
    public void RootMapReadsConstructedInstanceParameterSignatures()
    {
        var program = new FakeProgram();
        var method = Instance(
            Method(LeafKey, isStatic: false, parameters: [CliValueKind.ManagedReference]),
            CliTypeIdentity.Named(Assembly, "Roots", "Object", isValueType: false));
        var body = StructuredInstance(
            program,
            method,
            I(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Return));

        Assert.Empty(CreateAnalyzer(program).Analyze(new RootMapAnalysisRequest(
            body,
            Lookups.Of(new HashSet<EntityKey>()),
            Lookups.Of(new HashSet<string>()))).Safepoints);
    }

    [Fact]
    public void RootMapSkipsUnreachableBlocksWithNoDispatchTable()
    {
        var program = new FakeProgram();
        var body = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.Return),
            I(2, CilOperation.Return),
            I(3, CilOperation.Return));

        var map = new RootMapAnalyzer(
            EmptyValueLayouts.Instance,
            new StackStorageTypeAnalyzer(program, program, program, EmptyValueLayouts.Instance, new StackStorageContinuationAnalyzerFactory().Create(), new ExceptionalTransferClassifier()),
            new StackStorageContinuationAnalyzerFactory().Create(),
            new StackStorageAnchorPlanner(new StackStorageContinuationAnalyzerFactory().Create(), new ExceptionalTransferClassifier()),
            CreateRootDecisions(program),
            CreateCalleeArguments(program),
            new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), new NoFrameAddresses(), new EveryConstructedObject()).Analyze(new RootMapAnalysisRequest(
                body,
                Lookups.Of(new HashSet<EntityKey>()),
                Lookups.Of(new HashSet<string>())));

        Assert.Empty(map.Safepoints);
    }

    [Fact]
    public void AllocationCapabilityUsesRuntimeSafepointsForEveryCallOperandShape()
    {
        var program = new FakeProgram();
        var classifier = new AlwaysRuntimeSafepointClassifier();
        var analyzer = new AllocationCapabilityAnalyzer(
            program,
            program,
            program,
            classifier,
            EmptyIntrinsics.Instance,
            program, Triggers(program),
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier());
        var declaringType = CliTypeIdentity.Named(
            Assembly,
            "Roots",
            "RuntimeBoundary",
            false);
        var directBody = Structured(
            program,
            Method(EntryKey),
            I(0, CilOperation.Call, new CilOperand.Entity(LeafKey)),
            I(1, CilOperation.Return));
        var instanceBody = Structured(
            program,
            Method(EntryKey),
            I(
                0,
                CilOperation.Call,
                new CilOperand.MethodInstance(Instance(Method(LeafKey), declaringType))),
            I(1, CilOperation.Return));

        var direct = analyzer.Analyze(new AllocationCapabilityAnalysisRequest(
            new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = directBody },
            new Dictionary<string, StructuredMethod>(),
            new Dictionary<string, DispatchCallSiteModel>()));
        var constructed = analyzer.Analyze(new AllocationCapabilityAnalysisRequest(
            new Dictionary<EntityKey, StructuredMethod> { [EntryKey] = instanceBody },
            new Dictionary<string, StructuredMethod>(),
            new Dictionary<string, DispatchCallSiteModel>()));

        Assert.Contains(EntryKey, direct.Methods);
        Assert.Contains(EntryKey, constructed.Methods);
        Assert.Contains(EntryKey, direct.ReturnsAfterCollecting);
        Assert.Contains(EntryKey, constructed.ReturnsAfterCollecting);
        // Once whether the call may collect, and once whether it may collect and return.
        Assert.Equal(2, classifier.DefinitionCalls);
        Assert.Equal(2, classifier.InstanceCalls);
    }

    private static StructuredMethod Structured(
        FakeProgram program,
        MethodDefinitionModel method,
        CilInstruction first,
        params CilInstruction[] rest) =>
        StructuredWithLocals(program, method, [], 1, first, rest);

    private static StructuredMethod StructuredInstance(
        FakeProgram program,
        MethodInstanceModel method,
        CilInstruction first,
        params CilInstruction[] rest) =>
        StructuredInstanceWithLocals(program, method, [], 1, first, rest);

    private static StructuredMethod StructuredInstanceWithLocals(
        FakeProgram program,
        MethodInstanceModel method,
        ImmutableArray<CliValueKind> locals,
        int maxStack,
        CilInstruction first,
        params CilInstruction[] rest)
    {
        var body = new CilMethodBody(
            method.Definition, maxStack, locals, [first, .. rest])
        {
            MethodInstance = method,
        };
        var graph = CreateGraphBuilder().Build(body);
        var validated = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(graph);
        return CreateStructuredMethod(validated);
    }

    private static StructuredMethod StructuredWithLocals(
        FakeProgram program,
        MethodDefinitionModel method,
        ImmutableArray<CliValueKind> locals,
        int maxStack,
        CilInstruction first,
        params CilInstruction[] rest)
    {
        CilMethodBody body = new(method, maxStack, locals, [first, .. rest])
        {
            MethodInstance = DirectInstance(program, method),
        };
        var graph = CreateGraphBuilder().Build(body);
        var validated = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program).Validate(graph);
        return CreateStructuredMethod(validated);
    }

    private static CilInstruction I(
        int offset,
        CilOperation operation,
        CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    private static MethodDefinitionModel Method(
        EntityKey key,
        bool isStatic = true,
        string name = "Method",
        ImmutableArray<CliValueKind> parameters = default,
        int rva = 1) => new(
        key,
        TypeKey,
        name,
        isStatic,
        new MethodSignatureModel(
            CliValueKind.Void,
            parameters.IsDefault ? [] : parameters),
        rva);

    private static EntityKey Key(int token) => new(Assembly, token);

    private static MethodInstanceModel Instance(
        MethodDefinitionModel method,
        CliTypeIdentity declaringType) => new(
        method,
        declaringType,
        [],
        method.Signature);

    private static IRootMapAnalyzer CreateAnalyzer(FakeProgram program)
        => CreateAnalyzer(program, EmptyValueLayouts.Instance);

    private static IControlFlowGraphBuilder CreateGraphBuilder() =>
        ((IControlFlowGraphBuilderFactory)new ControlFlowGraphBuilderFactory()).Create();

    private static StructuredMethod CreateStructuredMethod(
        ValidatedControlFlowGraph validated)
    {
        var body = validated.Graph.MethodBody;
        var instance = body.MethodInstance ?? new MethodInstanceModel(
            body.Method,
            CliTypeIdentity.Named(
                body.Method.DeclaringType.Assembly,
                "Roots",
                "Object",
                isValueType: false),
            [],
            body.Method.Signature);
        if (body.MethodInstance is null)
        {
            validated = validated with
            {
                Graph = CreateGraphBuilder().Build(body with { MethodInstance = instance }),
            };
        }
        return new(instance, validated);
    }

    private static MethodInstanceModel DirectInstance(
        FakeProgram program,
        MethodDefinitionModel method)
    {
        var type = program.GetTypeDefinition(method.DeclaringType);
        return new(
            method,
            CliTypeIdentity.Named(
                method.DeclaringType.Assembly,
                type.Namespace,
                type.Name,
                type.IsValueType),
            [],
            method.Signature);
    }

    private sealed class Frame(RootSource? address) : IFrameAddressFinder
    {
        private readonly ImmutableHashSet<RootSource> _addresses = address is { } known ? [known] : [];

        public ImmutableDictionary<int, ImmutableHashSet<RootSource>> Find(ManagedMethodBody method, IReadOnlySet<int> offsets) =>
            offsets.ToImmutableDictionary(static offset => offset, offset => _addresses);
    }

    private static IRootMapAnalyzer CreateAnalyzer(
        FakeProgram program,
        IValueLayoutProvider layouts,
        IFrameAddressFinder? frameAddresses = null)
    {
        var analyzers = new IRootMapAnalyzer[]
        {
            new RootMapAnalyzer(
                layouts,
                new StackStorageTypeAnalyzer(program, program, program, layouts, new StackStorageContinuationAnalyzerFactory().Create(), new ExceptionalTransferClassifier()),
                new StackStorageContinuationAnalyzerFactory().Create(),
                new StackStorageAnchorPlanner(new StackStorageContinuationAnalyzerFactory().Create(), new ExceptionalTransferClassifier()),
                CreateRootDecisions(program),
                CreateCalleeArguments(program),
                new RootSlotAllocator(), new YoungObjectStoreFinderFactory().Create(), new NullStackValueFinder(), new VariableCopyStackValueFinder(), new ExceptionalTransferClassifier(), frameAddresses ?? new NoFrameAddresses(), new ConstructedObjectClassifier(program, program)),
        };
        return analyzers[0];
    }

#pragma warning disable CA1859 // Composition helper returns the capability contract used by the analyzer.
    private static IRootDecisionClassifier CreateRootDecisions(FakeProgram program) =>
        new RootDecisionClassifier(
            program,
            program,
            program,
            null,
            new RuntimeAllocationSafepointClassifier(), program, Triggers(program),
                StaticInitialization(program, program), InitializerAllocations(program), new UnconditionalSafepointClassifier(), new ExceptionalTransferClassifier(), CollectingTargets(program));
#pragma warning restore CA1859

    private static CollectingTargetClassifier CollectingTargets(FakeProgram program) =>
        new(new RuntimeAllocationSafepointClassifier(), Triggers(program), InitializerAllocations(program));

    private static NetWasm.Compiler.Core.Types.MethodInitializationTriggerClassifier Triggers(FakeProgram program) =>
        new(program, new NetWasm.Compiler.Core.Types.PreciseStaticConstructorClassifier(program));

    private static TypeInitializerAllocationClassifier InitializerAllocations(FakeProgram program) => new(program, program);

    private static CalleeArgumentRootingClassifier CreateCalleeArguments(FakeProgram program) =>
        new(program, program, null, new RuntimeAllocationSafepointClassifier(), program,
            Triggers(program), InitializerAllocations(program));

    private static IAllocationCapabilityAnalyzer CreateAllocationAnalyzer(
        FakeProgram program)
    {
        var analyzers = new IAllocationCapabilityAnalyzer[]
        {
            new AllocationCapabilityAnalyzer(
                program,
                program,
                program,
                new RuntimeAllocationSafepointClassifier(),
                EmptyIntrinsics.Instance,
                program, Triggers(program),
                StaticInitialization(program, program), new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier()),
        };
        return analyzers[0];
    }

    private sealed class EmptyValueLayouts : IValueLayoutProvider
    {
        public static EmptyValueLayouts Instance { get; } = new();

        public ValueLayout GetValueLayout(CliTypeIdentity type) =>
            new(type, sizeof(int), sizeof(int), []);
    }

    private sealed class EmptyIntrinsics : IRuntimeIntrinsicRegistry
    {
        public static EmptyIntrinsics Instance { get; } = new();

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }

    private sealed class SingleIntrinsic(EntityKey key) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.StringEqualsOrdinal;
            return method == key;
        }
    }

    private sealed class AlwaysRuntimeSafepointClassifier :
        IRuntimeAllocationSafepointClassifier
    {
        public int DefinitionCalls { get; private set; }

        public int InstanceCalls { get; private set; }

        public bool Classify(MethodDefinitionModel method, ITypeRepository types)
        {
            ++DefinitionCalls;
            return true;
        }

        public bool Classify(MethodInstanceModel method)
        {
            ++InstanceCalls;
            return true;
        }
    }

    private sealed class FakeProgram(bool leafHasInitializer = false, bool leafIsStatic = true,
        bool delegateType = false, string delegateMethodName = "Invoke", bool delegateMethodStatic = false,
        string? enumIntrinsicName = null, bool enumIntrinsicStatic = true, bool externalAccessor = false,
        bool beforeFieldInit = false, bool genericOwnerIsValueType = false,
        string leafName = "Method", string intrinsicNamespace = "System", string intrinsicTypeName = "Enum") :
        ITypeRepository,
        IFieldRepository,
        IMethodRepository,
        ISymbolFormatter,
        ITypeClassifier
    {
        public bool IsDelegateType(EntityKey type) => delegateType && type == DelegateTypeKey;

        private readonly ImmutableDictionary<EntityKey, MethodDefinitionModel> _methods =
            new Dictionary<EntityKey, MethodDefinitionModel>
            {
                [EntryKey] = Method(EntryKey, parameters: [CliValueKind.ManagedReference]),
                [AllocatorKey] = Method(
                    AllocatorKey,
                    parameters: [CliValueKind.ManagedReference]),
                [ConstructorKey] = Method(
                    ConstructorKey,
                    isStatic: false,
                    name: ".ctor",
                    parameters: [CliValueKind.I4]),
                [LeafKey] = Method(LeafKey, isStatic: leafIsStatic, name: leafName,
                    parameters: leafHasInitializer && leafIsStatic ? [CliValueKind.ManagedReference] : []) with
                {
                    DeclaringType = leafHasInitializer ? GenericTypeKey : TypeKey,
                },
                [ExternalKey] = Method(ExternalKey, isStatic: enumIntrinsicStatic, name: enumIntrinsicName ?? "Method", rva: 0) with
                {
                    DeclaringType = enumIntrinsicName is null ? TypeKey : EnumTypeKey,
                    UnsafeAccessor = externalAccessor ? new(1, "Target", true, false) : null,
                },
                [DelegateInvokeKey] = Method(DelegateInvokeKey, isStatic: delegateMethodStatic,
                    name: delegateMethodName, rva: 0) with
                { DeclaringType = DelegateTypeKey },
                [NativeKey] = Method(NativeKey, rva: 0) with
                {
                    NativeImport = new("mule", "collect", System.Reflection.MethodImportAttributes.CallingConventionCDecl,
                        false, false, null),
                },
                [JSImportKey] = Method(JSImportKey) with
                {
                    JSImport = new("run", "tests"),
                },
                [PairCallKey] = Method(PairCallKey) with
                {
                    Signature = MethodSignatureModel.Create(
                        CliTypeIdentity.Primitive("void", CliValueKind.Void), PairType),
                },
                [PairVirtualKey] = Method(PairVirtualKey, isStatic: false) with
                {
                    DeclaringType = ValueTypeKey,
                },
                [AddressCallKey] = Method(AddressCallKey) with
                {
                    Signature = MethodSignatureModel.Create(
                        CliTypeIdentity.Primitive("void", CliValueKind.Void),
                        CliTypeIdentity.ManagedByReference(PairType)),
                },
                [ReferenceVirtualKey] = Method(ReferenceVirtualKey, isStatic: false),
                [StaticInitializerKey] = new MethodDefinitionModel(
                    StaticInitializerKey,
                    GenericTypeKey,
                    ".cctor",
                    true,
                    MethodSignatureModel.Create(CliValueKind.Void),
                    1),
            }.ToImmutableDictionary();

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => key == EnumTypeKey
            ? new(key, intrinsicNamespace, intrinsicTypeName, false, [], [ExternalKey])
            : key == GenericTypeKey
            ? new(key, "Roots", "Cache`1", genericOwnerIsValueType, [StaticFieldKey],
                [StaticInitializerKey])
            { IsBeforeFieldInit = beforeFieldInit }
            : key == ValueTypeKey
                ? new(key, "Roots", "Pair", true, [], [PairVirtualKey])
                : new(key, "Roots", "Object", false, [],
                    [.. _methods.Values.Where(method => method.DeclaringType == key).Select(method => method.Key)]);

        public FieldDefinitionModel GetField(EntityKey key) => key == StaticFieldKey
            ? new(
                key,
                GenericTypeKey,
                "Value",
                CliTypeIdentity.GenericParameter(method: false, 0),
                true)
            : key == UninitializedStaticFieldKey
                ? new(
                    key,
                    TypeKey,
                    "Uninitialized",
                    CliTypeIdentity.Primitive("i4", CliValueKind.I4),
                    true)
            : throw new KeyNotFoundException();

        public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];

        public string Format(EntityKey key) => "Roots.Object";

        public string Format(MethodDefinitionModel method) =>
            $"Roots.Object::{method.Name}";
    }

    private sealed class FakeLayouts(CliTypeIdentity pair) : IValueLayoutProvider
    {
        public ValueLayout GetValueLayout(CliTypeIdentity type) =>
            type == pair ? new(type, 8, 4, [4]) : new(type, 4, 4, []);
    }

    // The static field initialization rules as the compiler composes them.
    private static NetWasm.Compiler.Core.Types.StaticFieldInitializationClassifier StaticInitialization(
        ITypeRepository types, IFieldRepository fields)
    {
        var accesses = new NetWasm.Compiler.Core.Types.StaticFieldAccessClassifier();
        return new(types, accesses, new NetWasm.Compiler.Core.Types.StaticFieldOwnerReader(fields),
            new NetWasm.Compiler.Core.Types.EntryStaticAccessReader(accesses));
    }
}
