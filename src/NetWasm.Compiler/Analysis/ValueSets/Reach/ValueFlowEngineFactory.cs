// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Analysis.ValueSets.Objects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal sealed class ValueFlowEngineFactory(
    IValueFlowSummarizerFactory summarizers,
    IMakeableTypeFinder makeableTypes,
    ITypeDefinitionResolver typeDefinitions,
    IArgumentTypeReader arguments,
    IRuntimeIntrinsicRegistry intrinsics,
    IRunningBodyClassifier runningBodies,
    IEntryCalledMethodClassifier entryCalled,
    IBaseTypeChainReader chains) : IValueFlowEngineFactory
{
    private readonly IValueFlowSummarizerFactory _summarizers = summarizers ?? throw new ArgumentNullException(nameof(summarizers));
    private readonly IMakeableTypeFinder _makeableTypes = makeableTypes ?? throw new ArgumentNullException(nameof(makeableTypes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IRunningBodyClassifier _runningBodies = runningBodies ?? throw new ArgumentNullException(nameof(runningBodies));
    private readonly IEntryCalledMethodClassifier _entryCalled = entryCalled ?? throw new ArgumentNullException(nameof(entryCalled));
    private readonly IBaseTypeChainReader _chains = chains ?? throw new ArgumentNullException(nameof(chains));

    public IValueFlowEngine Create(IReceiverFlowProgramView view, TypesUsedWithoutIL withoutIL, IUnseenFieldValueReader unseenFields,
        IMembership<EntityKey> alwaysSet, IMembership<EntityKey> constructed, ValueFlowScope scope)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(withoutIL);
        ArgumentNullException.ThrowIfNull(unseenFields);
        ArgumentNullException.ThrowIfNull(alwaysSet);
        ArgumentNullException.ThrowIfNull(constructed);
        ArgumentNullException.ThrowIfNull(scope);
        var graph = new ValueFlowGraph();
        var code = new RunningCode();
        var awaited = new AwaitedFields();
        var receivers = new ReceiverTypes(_makeableTypes.Find(view.Bodies));
        var types = new FollowedTypeReader(_typeDefinitions, scope.References);
        MethodInstanceModel[] constructors = [.. view.Entries.Where(static method => method.Definition.Name == ".cctor")];
        var classConstructors = new ClassConstructorStarter(constructors, code);
        var made = new MadeClassRecorder(new MadeTypeRecorder(classConstructors, receivers), _chains, constructed, graph);
        var unseen = new UnseenValueConnector(types, graph);
        var boundaries = new BoundaryOpener(code, unseen, _arguments, made);
        IBranchFollower branches = new EveryArmFollower(code);
        if (scope.OnlyFeasibleArms) branches = new FeasibleArmFollower(branches, graph, code);
        return new ValueFlowEngine(
            new ValueFlowRootOpener(view, _entryCalled, withoutIL.Made, code, made, boundaries),
            new MethodOpener(view.MethodBodies, _summarizers.Create(types, view.MethodBodies, view.DispatchSites, constructed, scope.References),
                [
                    new IntrinsicValueSeeder(_intrinsics, boundaries, unseen),
                    // It takes the handle of any type.
                    new RequestedClassConstructorSeeder(_intrinsics, new HashSet<RuntimeIntrinsic> { RuntimeIntrinsic.RunClassConstructor },
                        [.. constructors.Select(static constructor => constructor.DeclaringType)], classConstructors),
                    new RequestedClassConstructorSeeder(_intrinsics,
                        new HashSet<RuntimeIntrinsic> { RuntimeIntrinsic.MemberReadField, RuntimeIntrinsic.MemberWriteField },
                        withoutIL.ReflectedStatics, classConstructors),
                    new RuntimeAsyncResultSeeder(unseen),
                    new ReceiverValueSeeder(_arguments, unseen),
                    new EndingMethodSeeder(view.MethodBodies, _runningBodies, graph),
                ],
                classConstructors, unseen, code),
            new BlockOpener(new BlockPartOpener(new FieldOpener(unseenFields, alwaysSet, awaited, graph), new EdgeOpener(graph), classConstructors, made,
                new Dictionary<ValueCallKind, ICallFollower>
                {
                    [ValueCallKind.Direct] = new DirectCallFollower(constructed, graph, code),
                    [ValueCallKind.Dispatch] = new DispatchedCallFollower(view.DispatchTargets, types, receivers,
                        new DispatchTargetConnector(types, _arguments, unseen, graph, code), graph),
                    [ValueCallKind.Escape] = new EscapedCallFollower(boundaries),
                }), branches, graph, code),
            new UnsetFieldSeeder(awaited, graph), graph, code);
    }
}
