// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

internal static class FieldArgumentPlannerFactory
{
    public static FieldArgumentPlanner Create(IStructResultClassifier classifier, IInstanceFieldPlaceReader fields,
        IStructConventionCallClassifier calls, IWholeStoreTypeReader stores)
    {
        var preservation = new LanePreservationClassifier();
        return new(
            new FieldArgumentLayoutReader(classifier),
            new FieldArgumentUseScanner(
                new FieldArgumentUseReader(
                    new ForwardedCallFinder(calls, preservation),
                    new ReturnedArgumentFinder(),
                    new StoringInstructionFinder(stores),
                    new ParameterFieldChainReader(fields)),
                preservation));
    }
}
