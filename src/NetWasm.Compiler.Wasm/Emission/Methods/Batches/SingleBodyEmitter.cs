// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

internal sealed class SingleBodyEmitter : ISingleBodyEmitter
{
    public ManagedBodyEmission Emit(ManagedBodyWorker worker, ManagedBodySource source, InstructionModuleTarget target,
        IFunctionIndexResolver indices)
    {
        ArgumentNullException.ThrowIfNull(worker);
        ArgumentNullException.ThrowIfNull(source);
        var functions = new List<WasmFunctionDefinition>(1);
        var environments = new Dictionary<string, FilterEnvironmentLayout>(1, StringComparer.Ordinal);
        var emissions = new List<ManagedMethodEmissionRecord>(1);
        if (source.Instance is { } instance)
            worker.Constructed.Append(functions, environments, emissions, source.Identity, instance, source.Method,
                source.Roots, target, indices);
        else
            worker.Ordinary.Append(functions, environments, emissions, source.Identity, source.Definition, source.Method,
                source.Roots, target, indices);
        var environment = environments.Single();
        return new(functions.Single(), environment.Key, environment.Value, emissions.Single());
    }
}
