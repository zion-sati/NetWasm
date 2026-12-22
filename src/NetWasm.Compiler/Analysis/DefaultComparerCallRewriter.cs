// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class DefaultComparerCallRewriter(
    IDefaultComparerSelector comparers,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols,
    IConstrainedCallTargetResolver targets,
    IStackValueConsumerFinder consumers,
    ICalleeMethodBodyReader calleeBodies,
    INonFallthroughEntryFinder entries,
    bool devirtualize) : IMethodRewriteRule
{
    private readonly IDefaultComparerSelector _comparers = comparers ?? throw new ArgumentNullException(nameof(comparers));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly IConstrainedCallTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IStackValueConsumerFinder _consumers = consumers ?? throw new ArgumentNullException(nameof(consumers));
    private readonly ICalleeMethodBodyReader _calleeBodies = calleeBodies ?? throw new ArgumentNullException(nameof(calleeBodies));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        var instructions = body.Instructions.ToArray();
        var changed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            var call = instructions[index];
            if (call.Operation != CilOperation.Call)
            {
                continue;
            }

            if (_calledMethods.Resolve(call) is not { Definition.Name: "CreateDefaultComparer" } target ||
                _comparers.Select(target) is not var (comparerDefinition, comparerType, comparerArguments))
            {
                continue;
            }

            var constructor = comparerDefinition.Methods
                .Select(_methods.GetMethod)
                .ContractMember(method => method.Name == ".ctor" &&
                    !method.IsStatic &&
                    method.Signature.ParameterTypes.IsEmpty,
                    comparerDefinition.FullName, ".ctor", "of no parameters");
            var comparerConstructor = _methodInstances.ResolveMethodInstance(
                constructor.Key.Assembly,
                constructor.Key.MetadataToken,
                _symbols.Format(constructor),
                0,
                new CliGenericContext(comparerArguments, []));
            instructions[index] = call with
            {
                Operation = CilOperation.NewObject,
                Operand = new CilOperand.MethodInstance(comparerConstructor with
                {
                    DeclaringType = comparerType,
                }),
            };
            changed = true;
        }
        changed |= devirtualize && DevirtualizeDefaultCalls(body, instructions);
        return changed ? body with { Instructions = [.. instructions] } : body;
    }

    // EqualityComparer<T>.Default and Comparer<T>.Default hold the comparer
    // CreateDefaultComparer selects for T and are never null, so a virtual
    // call on what the getter returns reaches that comparer's override. The
    // call becomes direct, and the inliner can take the override and the
    // comparison it makes, as .NET's JIT devirtualizes the default comparers.
    private bool DevirtualizeDefaultCalls(CilMethodBody body, CilInstruction[] instructions)
    {
        IReadOnlySet<int>? entries = null;
        var changed = false;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (body.Instructions[index].Operation != CilOperation.Call ||
                _calledMethods.Resolve(body.Instructions[index]) is not { Definition.Name: "get_Default" } getter ||
                _comparers.Select(getter) is not var (definition, type, arguments))
            {
                continue;
            }
            var owner = _symbols.Format(getter.Definition.DeclaringType);
            entries ??= _entries.Find(body);
            if (_consumers.Find(body.Instructions, entries, index) is not { } consumer ||
                body.Instructions[consumer].Operation != CilOperation.CallVirtual ||
                body.Instructions[consumer - 1].Operation == CilOperation.Constrained ||
                _calledMethods.Resolve(body.Instructions[consumer]) is not { Definition.IsStatic: false } declared ||
                _symbols.Format(declared.Definition.DeclaringType) != owner ||
                // Only the comparer's own override; an inherited one stays virtual.
                _targets.Resolve(new ConstrainedCallTargetRequest(
                    type, definition, declared.Definition, declared.Signature, arguments, [])) is not
                    {
                        IsStatic: false, HasManagedBody: true,
                    } implementation ||
                implementation.DeclaringType != definition.Key)
            {
                continue;
            }
            var direct = _methodInstances.ResolveMethodInstance(
                implementation.Key.Assembly,
                implementation.Key.MetadataToken,
                _symbols.Format(implementation),
                0,
                new CliGenericContext(arguments, [])) with
            {
                DeclaringType = type,
            };
            instructions[consumer] = instructions[consumer] with
            {
                Operation = CilOperation.Call,
                Operand = new CilOperand.MethodInstance(direct),
            };
            // A default comparer keeps no state, and where its method never reads this (every upstream default
            // comparer's Equals, Compare and GetHashCode) the call needs no receiver: the getter and the comparer
            // class's initialization check it makes go, as the JIT finds the class initialized and drops the unused
            // receiver. The class is beforefieldinit, so its initialization may wait for a read of its field.
            if (!ReadsReceiver(direct))
            {
                instructions[index] = instructions[index] with
                {
                    Operation = CilOperation.LoadNull,
                    Operand = new CilOperand.None(),
                };
            }
            changed = true;
        }
        return changed;
    }

    // Whether the method reads, writes or takes the address of its this argument; true where its body is unknown.
    private bool ReadsReceiver(MethodInstanceModel method) =>
        !_calleeBodies.TryReadMethodBody(method, out var body) ||
        body.Instructions.Any(static instruction =>
            instruction is
            {
                Operation: CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or CilOperation.StoreArgument,
                Operand: CilOperand.Index { Value: 0 },
            });
}
