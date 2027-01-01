// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Analysis.ValueSets.Objects;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ValueSets;

// What the program's fields may hold unseen is found once for every run.
internal sealed class ValueFlowRunner(
    IViewedTypeFinder viewedTypes,
    IUnseenFieldValueReaderFactory unseenFields,
    IAlwaysSetFieldFinder alwaysSetFields,
    IConstructedClassFinder constructedClasses,
    IValueFlowEngineFactory engines) : IValueFlowRunner
{
    private readonly IViewedTypeFinder _viewedTypes = viewedTypes ?? throw new ArgumentNullException(nameof(viewedTypes));
    private readonly IUnseenFieldValueReaderFactory _unseenFields = unseenFields ?? throw new ArgumentNullException(nameof(unseenFields));
    private readonly IAlwaysSetFieldFinder _alwaysSetFields = alwaysSetFields ?? throw new ArgumentNullException(nameof(alwaysSetFields));
    private readonly IConstructedClassFinder _constructedClasses = constructedClasses ?? throw new ArgumentNullException(nameof(constructedClasses));
    private readonly IValueFlowEngineFactory _engines = engines ?? throw new ArgumentNullException(nameof(engines));

    public ValueFlowRuns Run(ReachableProgram program, ReachabilityRoots roots, ImmutableArray<ValueFlowScope> scopes)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var view = new ReachableProgramFlowView(program, roots);
        ImmutableArray<ManagedMethodBody> bodies = [.. view.Bodies];
        var unseen = _unseenFields.Create(program, _viewedTypes.Find(view));
        var alwaysSet = _alwaysSetFields.Find(program, bodies);
        var constructed = _constructedClasses.Find(program);
        var withoutIL = new TypesUsedWithoutIL(program.UninitializedObjectTypes,
            [.. program.FieldDescriptors.Values.Where(static field => field.Definition.IsStatic).Select(static field => field.DeclaringType)]);
        return new(bodies,
            [.. scopes.Select(scope => _engines.Create(view, withoutIL, unseen, alwaysSet, constructed, scope).Run())]);
    }
}
