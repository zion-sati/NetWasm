// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

internal sealed class RuntimeGenericArgumentMetadataBuilder(
    ReachableProgram program,
    ManagedStaticDataBuildState state) : IRuntimeGenericArgumentMetadataBuilder
{
    private readonly ReachableProgram _program = program ??
        throw new ArgumentNullException(nameof(program));
    private readonly ManagedStaticDataBuildState _state = state ??
        throw new ArgumentNullException(nameof(state));

    public void Build()
    {
        if (!_program.RequiresGenericArguments)
        {
            return;
        }

        var typeIds = _state.PendingTypeFacts.ToDictionary(
            facts => facts.Identity,
            facts => facts.TypeId);
        // In a program that takes the place of a running one, a type keeps the number that one gave it.
        var running = _program.Numbers.Types;
        var nextTypeId = typeIds.Values.Concat(running.Values.Select(static number => number.TypeId)).DefaultIfEmpty(0).Max() + 1;
        var existingFactsCount = _state.PendingTypeFacts.Count;
        for (int index = 0; index < existingFactsCount; index++)
        {
            var facts = _state.PendingTypeFacts[index];
            var arguments = GetArguments(facts);
            if (arguments.IsDefaultOrEmpty)
            {
                continue;
            }

            var argumentTypeIds = ImmutableArray.CreateBuilder<int>(arguments.Length);
            foreach (var argument in arguments)
            {
                if (!typeIds.TryGetValue(argument.Identity, out var typeId))
                {
                    if (argument.Identity.Shape != CliTypeShape.GenericTypeParameter)
                    {
                        throw new CompilerException(new CompilerDiagnostic(
                            DiagnosticCode.RuntimeContract,
                            $"runtime generic argument '{argument.Identity}' has no type descriptor"));
                    }

                    typeId = running.TryGetValue(argument.Identity.CanonicalName, out var kept) ? kept.TypeId : nextTypeId++;
                    typeIds.Add(argument.Identity, typeId);
                    _state.MetadataTypeDescriptors.Add(new(argument.Identity, typeId)
                    {
                        GenericParameterName = argument.Name,
                    });
                    _state.PendingTypeFacts.Add(new PendingRuntimeTypeFacts(
                        argument.Identity,
                        Definition: null,
                        typeId));
                }
                argumentTypeIds.Add(typeId);
            }

            _state.PendingTypeFacts[index] = facts with
            {
                GenericArgumentTypeIds = argumentTypeIds.ToImmutable(),
            };
        }
    }

    private static ImmutableArray<RuntimeGenericArgument> GetArguments(
        PendingRuntimeTypeFacts facts)
    {
        if (facts.Identity.Shape == CliTypeShape.GenericInstantiation)
        {
            return [.. facts.Identity.TypeArguments.Select(argument =>
                GetConstructedArgument(facts, argument))];
        }
        if (facts.Identity.Shape != CliTypeShape.Named ||
            facts.Definition is not { GenericArity: > 0 } definition)
        {
            return [];
        }
        if (definition.GenericParameterNames.Length != definition.GenericArity)
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"type definition '{definition.Key}' has inconsistent generic parameter names"));
        }

        return [.. Enumerable.Range(0, definition.GenericArity).Select(index =>
            new RuntimeGenericArgument(
                CliTypeIdentity.ScopedGenericParameter(
                    facts.Identity.CanonicalName,
                    method: false,
                    index),
                definition.GenericParameterNames[index]))];
    }

    private static RuntimeGenericArgument GetConstructedArgument(
        PendingRuntimeTypeFacts facts,
        CliTypeIdentity argument)
    {
        if (argument.Shape != CliTypeShape.GenericTypeParameter)
        {
            return new(argument, Name: null);
        }
        var definition = facts.Definition ?? throw new CompilerException(
            new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"constructed type '{facts.Identity}' has no type definition"));
        if ((uint)argument.GenericParameterIndex >=
            (uint)definition.GenericParameterNames.Length)
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"constructed type '{facts.Identity}' has an invalid generic parameter index"));
        }
        return new(
            CliTypeIdentity.ScopedGenericParameter(
                facts.Identity.ElementType!.CanonicalName,
                method: false,
                argument.GenericParameterIndex),
            definition.GenericParameterNames[argument.GenericParameterIndex]);
    }

    private readonly record struct RuntimeGenericArgument(
        CliTypeIdentity Identity,
        string? Name);
}
