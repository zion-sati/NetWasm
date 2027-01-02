// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Where every constructor stores one type in a field, a query for its attributes becomes the answer, in the method that asks. A later
// edit may bring back a store of another type that the last whole compile had. Nothing it adds is new then, so nothing would tell that
// the method has an old answer: only a whole compile looks at both.
internal sealed class HeldTypeQueryObstacleFinder(IMethodBodyReaderFactory bodies, IMethodInstanceResolverFactory instances, ICalledMethodResolverFactory calls,
    IHeldTypeFieldClassifier held) : IHeldTypeQueryObstacleFinder
{
    private readonly IMethodBodyReaderFactory _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IMethodInstanceResolverFactory _instances = instances ?? throw new ArgumentNullException(nameof(instances));
    private readonly ICalledMethodResolverFactory _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IHeldTypeFieldClassifier _held = held ?? throw new ArgumentNullException(nameof(held));

    public string? Find(EditedMethods analyzed, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        // Any other build has all that a method adds in its contribution, and an edit that brings a store back changes that of the constructor.
        if (request.Inputs.Previous.Items.Count == 0) return null;
        var bodies = _bodies.Create(request.Metadata, request.Preparation.OptimizationSettings.RuntimeAsyncLowering());
        var calls = _calls.Create(metadata.Methods, _instances.Create(request.Metadata), metadata.Symbols);
        // The answer has taken the place of the query in the body that was analyzed. A method that the compiler writes has no other body to ask in.
        return analyzed.Methods.Select(static method => method.Method).FirstOrDefault(method => method.Definition.RelativeVirtualAddress != 0 && Asks(bodies.ReadMethodBody(method))) is { } asking
            ? $"{asking.CanonicalName} asks for the attributes of the type in a field, which only a full compile answers"
            : null;

        bool Asks(CilMethodBody body) =>
            body.Instructions.Any(instruction => instruction.Operation == CilOperation.LoadField && _held.Classify(metadata.Fields.GetField(CilOperands.FieldKey(instruction.Operand)))) &&
            body.Instructions.Any(instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual && calls.Resolve(instruction) is { } called && AttributeQueryApis.IsQuery(called));
    }
}
