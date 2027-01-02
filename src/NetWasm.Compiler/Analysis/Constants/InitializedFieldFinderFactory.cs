// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Constants;

// Composes the finder of the fields constructors store before anything can read them.
internal static class InitializedFieldFinderFactory
{
    internal static IInitializedFieldFinder Create(IStackEffectResolver effects, ICalledMethodResolver calls,
        IFieldRepository fields, IBaseTypeChainReader chains)
    {
        var unsetFields = new UnsetFieldFailer();
        var accesses = new ConstructorFieldAccessRecorder();
        var escapes = new ConstructorEscapeRecorder(unsetFields);
        var constructorCalls = new ConstructorCallReader();
        var walk = new ConstructorFieldWalk(effects, calls, unsetFields, escapes);
        var constructed = new BaseConstructedFieldReader(fields, chains);
        var steps = new InstanceConstructorStepFactory(constructed, accesses, escapes, constructorCalls);
        var instanceFlow = new InstanceConstructorFieldFlow(walk, steps);
        return new InitializedFieldFinder(
            new InstanceConstructorFieldStores(instanceFlow),
            new ConstructorObjectKeeping(instanceFlow),
            new ClassConstructorFieldStores(walk, new ClassConstructorStep(
                new OwnStaticFieldClassifier(new StaticFieldOwnerReader(fields)), accesses, escapes, constructorCalls)),
            new CreatingMethodFinder(),
            new CreatedObjectFieldStores(walk, new CreatedObjectStepFactory(steps, constructed, escapes)),
            chains);
    }
}
