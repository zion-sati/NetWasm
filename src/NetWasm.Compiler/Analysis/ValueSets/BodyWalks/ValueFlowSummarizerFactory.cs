// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal sealed class ValueFlowSummarizerFactory(
    ICalledMethodResolver calls,
    IValueFieldReader fields,
    IArgumentTypeReader arguments,
    ITypeOperandResolver typeOperands,
    IDispatchSiteKeyBuilder siteKeys,
    IDelegateTypeRecognizer delegates,
    ILaterAnsweredQueryClassifier laterAnswers,
    IRuntimeIntrinsicRegistry intrinsics,
    ITypeDefinitionResolver typeDefinitions,
    IRunningBodyClassifier runningBodies,
    int variableAllowance) : IValueFlowSummarizerFactory
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IValueFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly ITypeOperandResolver _typeOperands = typeOperands ?? throw new ArgumentNullException(nameof(typeOperands));
    private readonly IDispatchSiteKeyBuilder _siteKeys = siteKeys ?? throw new ArgumentNullException(nameof(siteKeys));
    private readonly IDelegateTypeRecognizer _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly ILaterAnsweredQueryClassifier _laterAnswers = laterAnswers ?? throw new ArgumentNullException(nameof(laterAnswers));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IRunningBodyClassifier _runningBodies = runningBodies ?? throw new ArgumentNullException(nameof(runningBodies));

    public IValueFlowSummarizer Create(IFollowedTypeReader types, IEntryLookup<string, ManagedMethodBody> bodies,
        IMembership<string> dispatchSites, IMembership<EntityKey> constructed, bool followsReferences)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(bodies);
        ArgumentNullException.ThrowIfNull(dispatchSites);
        ArgumentNullException.ThrowIfNull(constructed);
        var comparisons = new ValueComparisonReader();
        var compared = new ComparedValueReader(comparisons);
        var kept = new KeptValueReader(types);
        var values = new TypedValueFlow(types, kept);
        var uses = new FieldUseRecorder(types);
        var passer = new CallArgumentPasser(values);
        var carried = new CarriedSlotClassifier(followsReferences);
        var unknown = new UnknownValueStep();
        var invokes = new DelegateInvokeClassifier(_delegates);
        IValueFlowStep[] steps =
        [
            new ConstantValueStep(), new DuplicatedValueStep(), new DroppedValueStep(),
            new VariableLoadStep(), new VariableStoreStep(kept),
            new FieldLoadStep(_fields, uses, constructed), new FieldStoreStep(_fields, uses, values), new FieldAddressStep(_fields, uses),
            new OffsetValueStep(), new ConvertedValueStep(),
            new ComparisonStep(compared), new ComparisonBranchStep(compared), new TruthBranchStep(comparisons),
            new CastStep(types, _typeOperands, new BoxHoldingTypeClassifier(_typeDefinitions)), new TypeTestStep(carried),
            new BoxStep(_typeOperands, new NullableTypeResolver(), new ChangeableStructClassifier()),
            new SelectStep(), new AndStep(), new OrStep(),
            new MadeObjectStep(unknown), new NewObjectStep(_calls, passer), new FunctionAddressStep(_calls),
            new NullAnsweringCallStep(
                new CallStep(_calls, passer, _siteKeys, dispatchSites, new ReceiverReadingCallClassifier(), invokes,
                    new CallEndReader(invokes, _laterAnswers, _intrinsics), new CallResultReader(types, invokes, _laterAnswers)),
                _calls, new NullAnswerReader(bodies, _runningBodies)),
            new ReturnStep(values), new StopStep(constructed),
        ];
        return new ValueFlowSummarizer(steps, unknown, new TrackedVariablesFactory(types, _arguments, variableAllowance), carried, new BlockValueConnector(carried));
    }
}
