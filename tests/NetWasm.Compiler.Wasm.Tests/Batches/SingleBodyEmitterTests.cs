// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests.Batches;

public sealed class SingleBodyEmitterTests
{
    private static readonly ManagedBodyEmission Given = BatchFixtures.Emission([0x00, 0x0B], environment: "env");
    private readonly InstructionModuleTarget _target = EmitterTestSupport.CreateInstructionModuleTarget();
    private readonly IFunctionIndexResolver _indices = EmitterTestSupport.CreateFunctionIndexResolver();
    private readonly SingleBodyEmitter _emitter = new();

    // A definition is appended by its key and a constructed method by its instance; the body is the one appended.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBodyTheWorkersEmittersAppendIsGivenWithItsEnvironmentAndRecord(bool isConstructed)
    {
        var appenders = new Appenders(_target, _indices);
        var worker = BatchFixtures.Worker(ordinary: appenders, constructed: appenders);
        var instance = isConstructed ? BatchFixtures.Instance() : null;

        var emission = _emitter.Emit(worker, BatchFixtures.Source(instance), _target, _indices);

        Assert.Same(instance, appenders.Constructed);
        Assert.Equal(isConstructed ? null : BatchFixtures.Key, appenders.Definition);
        Assert.Same(Given.Function, emission.Function);
        Assert.Equal("env", emission.EnvironmentKey);
        Assert.Same(Given.Environment, emission.Environment);
        Assert.Same(Given.Record, emission.Record);
        Assert.Empty(emission.Dependencies);
    }

    [Fact]
    public void AWorkerAndASourceAreRequired()
    {
        Assert.Throws<ArgumentNullException>("worker", () => _emitter.Emit(null!, null!, null!, null!));
        Assert.Throws<ArgumentNullException>("source", () => _emitter.Emit(BatchFixtures.Worker(), null!, null!, null!));
    }

    private sealed class Appenders(InstructionModuleTarget expectedTarget, IFunctionIndexResolver expectedIndices) :
        IManagedDefinitionFunctionAppender, IConstructedMethodFunctionAppender
    {
        public EntityKey? Definition { get; private set; }

        public MethodInstanceModel? Constructed { get; private set; }

        public void Append(IList<WasmFunctionDefinition> functions, IDictionary<string, FilterEnvironmentLayout> filterEnvironments,
            ICollection<ManagedMethodEmissionRecord> emissions, ManagedMethodIdentity callerIdentity, EntityKey methodKey,
            StructuredMethod structured, MethodRootMap rootMap, InstructionModuleTarget target,
            IFunctionIndexResolver functionIndices)
        {
            Definition = methodKey;
            Append(functions, filterEnvironments, emissions, callerIdentity, structured, rootMap, target, functionIndices);
        }

        public void Append(IList<WasmFunctionDefinition> functions, IDictionary<string, FilterEnvironmentLayout> filterEnvironments,
            ICollection<ManagedMethodEmissionRecord> emissions, ManagedMethodIdentity callerIdentity, MethodInstanceModel method,
            StructuredMethod structured, MethodRootMap rootMap, InstructionModuleTarget target,
            IFunctionIndexResolver functionIndices)
        {
            Constructed = method;
            Append(functions, filterEnvironments, emissions, callerIdentity, structured, rootMap, target, functionIndices);
        }

        private void Append(IList<WasmFunctionDefinition> functions, IDictionary<string, FilterEnvironmentLayout> environments,
            ICollection<ManagedMethodEmissionRecord> emissions, ManagedMethodIdentity identity, StructuredMethod method,
            MethodRootMap roots, InstructionModuleTarget target, IFunctionIndexResolver indices)
        {
            Assert.Equal("Program::Run", identity.CanonicalName);
            Assert.Same(BatchFixtures.Method, method);
            Assert.Same(BatchFixtures.Roots, roots);
            Assert.Same(expectedTarget, target);
            Assert.Same(expectedIndices, indices);
            functions.Add(Given.Function);
            environments.Add(Given.EnvironmentKey, Given.Environment);
            emissions.Add(Given.Record);
        }
    }
}
