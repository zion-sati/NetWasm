// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

internal sealed class ReceiverFlowSummarizerFactory(
    ICalledMethodResolver calls,
    ITypeOperandResolver typeOperands,
    IFieldRepository fields,
    IDelegateTypeRecognizer delegates,
    IDispatchSiteKeyBuilder siteKeys,
    IRuntimeWrittenFields runtimeFields,
    IReflectionObjectBounds reflectionObjects,
    ITypeIdentityResolver typeIdentities,
    IReceiverFlowInlineArrays inlineArrays,
    IPlacedReferenceReader placedReferences) : IReceiverFlowSummarizerFactory
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ITypeOperandResolver _typeOperands = typeOperands ?? throw new ArgumentNullException(nameof(typeOperands));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IDelegateTypeRecognizer _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly IDispatchSiteKeyBuilder _siteKeys = siteKeys ?? throw new ArgumentNullException(nameof(siteKeys));
    private readonly IRuntimeWrittenFields _runtimeFields = runtimeFields ?? throw new ArgumentNullException(nameof(runtimeFields));
    private readonly IReflectionObjectBounds _reflectionObjects =
        reflectionObjects ?? throw new ArgumentNullException(nameof(reflectionObjects));
    private readonly ITypeIdentityResolver _typeIdentities =
        typeIdentities ?? throw new ArgumentNullException(nameof(typeIdentities));
    private readonly IReceiverFlowInlineArrays _inlineArrays = inlineArrays ?? throw new ArgumentNullException(nameof(inlineArrays));
    private readonly IPlacedReferenceReader _placedReferences =
        placedReferences ?? throw new ArgumentNullException(nameof(placedReferences));
    private readonly DroppedLoadFinder _droppedLoads = new();
    private readonly AddressCallClassifier _addressCalls = new();
    private readonly AddressUseResolver _addressUses = new(new AddressMemoryFinder());

    public IReceiverFlowSummarizer Create(Func<string, bool> isDispatchSite) =>
        new ReceiverFlowSummarizer(_calls, _typeOperands, _fields, _delegates, _siteKeys,
            isDispatchSite ?? throw new ArgumentNullException(nameof(isDispatchSite)), new ReachingStores(StoredSlots.Locals),
            _runtimeFields, _reflectionObjects, _typeIdentities, _inlineArrays, _droppedLoads, _addressCalls, _addressUses,
            _placedReferences);
}
