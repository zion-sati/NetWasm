// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// A method marked MethodImplOptions.Synchronized holds a monitor while it runs, as .NET's runtime holds it: its object's
// for an instance method, its type's for a static one (the exact instantiation's). Its body becomes what a lock
// statement around it lowers to: the object in a local, then a try that enters it and runs the body, whose returns
// leave to one return after a finally that exits it if it was entered. The exit is Monitor.ExitHeld, as the entry
// precedes it; the body's own Monitor calls stay as written, so a body that exits the monitor itself names Monitor.Exit
// and the finally's exit throws SynchronizationLockException, as desktop's does. It runs after MonitorExitPairingRewriter,
// which never sees the entry.
// .NET's runtime does not load a value type with a synchronized method ("Synchronized Method in Value Type."), and C#
// rejects a synchronized async method (CS4015): reaching either fails the build.
internal sealed class SynchronizedMethodRewriter(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances =
        methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private Members? _members;

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var definition = body.Method;
        if (!definition.IsSynchronized) return body;
        var method = body.MethodInstance ?? throw new InvalidOperationException(
            $"The synchronized method '{_symbols.Format(definition)}' has no instance to lock.");
        if (method.DeclaringType.IsValueType)
        {
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.UnsupportedMetadata,
                $"'{_symbols.Format(definition)}' is synchronized in a value type, which .NET does not load " +
                "(TypeLoadException: Synchronized Method in Value Type.)"));
        }
        if (definition.IsRuntimeAsync || definition.RuntimeAsyncBodyOf is not null)
        {
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.UnsupportedMetadata,
                $"'{_symbols.Format(definition)}' is both synchronized and async, which C# rejects (CS4015)"));
        }
        var members = Find();
        var instructions = body.Instructions;
        var lockObject = body.Locals.Length;
        var taken = lockObject + 1;
        var returns = definition.Signature.ReturnType == CliValueKind.Void ? null : (int?)(taken + 1);
        var first = instructions[0];
        var last = instructions[^1];

        var code = new List<CilInstruction>();
        void Add(CilInstruction origin, CilOperation operation, CilOperand operand) =>
            code.Add(new(code.Count, code.Count + 1, operation, operand)
            {
                OriginalOffset = origin.SourceOffset,
                SequencePointOffset = origin.SequencePointOffset,
            });

        if (definition.IsStatic)
        {
            Add(first, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(method.DeclaringType));
            Add(first, CilOperation.Call, new CilOperand.MethodInstance(members.TypeFromHandle));
        }
        else
        {
            Add(first, CilOperation.LoadArgument, new CilOperand.Index(0));
        }
        Add(first, CilOperation.StoreLocal, new CilOperand.Index(lockObject));
        Add(first, CilOperation.LoadInt32, new CilOperand.ConstantI4(0));
        Add(first, CilOperation.StoreLocal, new CilOperand.Index(taken));
        var tryStart = code.Count;
        Add(first, CilOperation.LoadLocal, new CilOperand.Index(lockObject));
        Add(first, CilOperation.LoadLocalAddress, new CilOperand.Index(taken));
        Add(first, CilOperation.Call, new CilOperand.MethodInstance(members.Enter));

        // Where each instruction of the body now starts; the body's end is where the finally starts.
        var starts = new Dictionary<int, int>(instructions.Length + 1);
        var bodyStart = code.Count;
        var position = bodyStart;
        foreach (var instruction in instructions)
        {
            starts.Add(instruction.Offset, position);
            position += instruction.Operation == CilOperation.Return ? returns is null ? 1 : 2 : 1;
        }
        var handlerStart = position;
        starts.Add(last.NextOffset, handlerStart);
        var exit = handlerStart + 5;
        foreach (var instruction in instructions)
        {
            if (instruction.Operation == CilOperation.Return)
            {
                if (returns is { } local) Add(instruction, CilOperation.StoreLocal, new CilOperand.Index(local));
                Add(instruction, CilOperation.Leave, new CilOperand.BranchTarget(exit));
                continue;
            }
            code.Add(instruction with
            {
                Offset = code.Count,
                NextOffset = code.Count + 1,
                Operand = RenumberedInstructions.Operand(instruction.Operand, starts),
                OriginalOffset = instruction.SourceOffset,
            });
        }
        Add(last, CilOperation.LoadLocal, new CilOperand.Index(taken));
        Add(last, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(handlerStart + 4));
        Add(last, CilOperation.LoadLocal, new CilOperand.Index(lockObject));
        Add(last, CilOperation.Call, new CilOperand.MethodInstance(members.ExitHeld));
        Add(last, CilOperation.EndFinally, new CilOperand.None());
        if (returns is { } result) Add(last, CilOperation.LoadLocal, new CilOperand.Index(result));
        Add(last, CilOperation.Return, new CilOperand.None());

        var lockType = definition.IsStatic ? members.TypeFromHandle.Signature.ReturnSignatureType : method.DeclaringType;
        CliTypeIdentity[] added = returns is null
            ? [lockType, CliTypeIdentity.FromStackKind(CliValueKind.I4)]
            : [lockType, CliTypeIdentity.FromStackKind(CliValueKind.I4), method.Signature.ReturnSignatureType];
        return body with
        {
            MaxStack = Math.Max(body.MaxStack, 2),
            Locals = body.Locals.AddRange(added.Select(type => type.StackKind)),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(added),
            Instructions = [.. code],
            // The new region encloses every other, so it comes last.
            ExceptionRegions =
            [
                .. body.ExceptionRegions.Select(region => RenumberedInstructions.Region(region, starts)),
                new CilExceptionRegion(CilExceptionRegionKind.Finally, tryStart, handlerStart - tryStart, handlerStart, 5,
                    null, null),
            ],
        };
    }

    private Members Find()
    {
        if (_members is not null) return _members;
        MethodInstanceModel One(string type, string name, int parameters)
        {
            var found = _types.FindType(type, "a synchronized method").Methods.Select(_methods.GetMethod)
                .Where(method => method.IsStatic && method.Name == name && method.Signature.ParameterTypes.Length == parameters)
                .Take(2).ToArray();
            return found.Length == 1
                ? _methodInstances.ResolveMethodInstance(found[0].Key.Assembly, found[0].Key.MetadataToken,
                    _symbols.Format(found[0]), 0)
                : throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.RuntimeContract,
                    $"{type} must define exactly one static '{name}' of {parameters} parameter(s)"));
        }
        return _members = new Members(One("System.Threading.Monitor", "Enter", 2),
            One("System.Threading.Monitor", "ExitHeld", 1), One("System.Type", "GetTypeFromHandle", 1));
    }

    private sealed record Members(MethodInstanceModel Enter, MethodInstanceModel ExitHeld, MethodInstanceModel TypeFromHandle);
}
