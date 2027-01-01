// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class AddedFilterFunctionEmitterTests
{
    private readonly ManagedBodyEmission _body = new(null!, "body", FilterEnvironmentLayout.Empty, new("Run", "body", null!));
    private readonly InstructionModuleTarget _target = EmitterTestSupport.CreateInstructionModuleTarget(new FakeProgram());
    private readonly IFunctionIndexResolver _indices = EmitterTestSupport.CreateFunctionIndexResolver();

    // The first function takes the first index of the edit's, and the dispatcher asks the one before it for the filters that were there.
    [Fact]
    public void TheFiltersAndTheirDispatcherAreEmitted()
    {
        ImmutableArray<FilterFunclet> filters = [new(8, new("Run"), null!, null!)];
        var functions = new Filters(this);
        var dispatcher = new Dispatcher();

        var code = new AddedFilterFunctionEmitter(functions, dispatcher).Emit(new(filters, 40, 41), [_body], _target, _indices);

        Assert.Equal(["filter.8"], code.Functions.Select(static function => function.Name));
        Assert.Equal((RuntimeAbi.ManagedFilterDispatcher, CliValueKind.I4), (code.Dispatcher.Name, code.Dispatcher.Type.Result));
        Assert.Equal([CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedAddress], code.Dispatcher.Type.Parameters.ToArray());
        Assert.Equal([9], code.Dispatcher.Body);
        Assert.Equal(filters, dispatcher.Filters);
        Assert.Equal((40, 41), (dispatcher.Functions![8], dispatcher.Earlier));
        Assert.Equal("generated:netwasm.filter#1", AddedFilterFunctionEmitter.DispatcherSymbol);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var emitter = new AddedFilterFunctionEmitter(new Filters(this), new Dispatcher());
        var added = new AddedFilters([], 40, 40);

        Assert.Throws<ArgumentNullException>("added", () => emitter.Emit(null!, [_body], _target, _indices));
        Assert.Throws<ArgumentNullException>("bodies", () => emitter.Emit(added, null!, _target, _indices));
        Assert.Throws<ArgumentNullException>("target", () => emitter.Emit(added, [_body], null!, _indices));
        Assert.Throws<ArgumentNullException>("functions", () => emitter.Emit(added, [_body], _target, null!));
        Assert.Throws<ArgumentNullException>("filters", () => new AddedFilterFunctionEmitter(null!, new Dispatcher()));
        Assert.Throws<ArgumentNullException>("dispatcher", () => new AddedFilterFunctionEmitter(new Filters(this), null!));
    }

    private sealed class Filters(AddedFilterFunctionEmitterTests test) : IFilterFunctionSetAppender
    {
        public void Append(IList<WasmFunctionDefinition> functions, int importCount, IDictionary<int, int> indices, IReadOnlyList<FilterFunclet> funclets,
            IReadOnlyDictionary<string, FilterEnvironmentLayout> environments, InstructionModuleTarget target, IFunctionIndexResolver functionIndices,
            IList<ManagedMethodEmissionRecord> managedMethodEmissions)
        {
            Assert.Equal(("body", test._body.Environment), (environments.Single().Key, environments.Single().Value));
            // A filter's code counts as its method's.
            Assert.Same(test._body.Record, Assert.Single(managedMethodEmissions));
            Assert.Same(test._target, target);
            Assert.Same(test._indices, functionIndices);
            foreach (var filter in funclets)
            {
                indices.Add(filter.Id, importCount + functions.Count);
                functions.Add(new($"filter.{filter.Id}", WasmFunctionType.Create(CliValueKind.I4), [1]));
            }
        }
    }

    private sealed class Dispatcher : IFilterDispatcherEmitter
    {
        public ImmutableArray<FilterFunclet> Filters { get; private set; }
        public IReadOnlyDictionary<int, int>? Functions { get; private set; }
        public int? Earlier { get; private set; }

        public byte[] Emit(ImmutableArray<FilterFunclet> filters, IReadOnlyDictionary<int, int> functionIndices, int? earlier)
        {
            (Filters, Functions, Earlier) = (filters, functionIndices, earlier);
            return [9];
        }
    }
}
