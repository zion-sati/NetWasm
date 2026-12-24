// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Attributes;

// Builder: the words that name an attribute query, as a person reads the reference.
internal sealed class AttributeQueryPhraser(ISymbolFormatter symbols) : IAttributeQueryPhraser
{
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public string Phrase(AttributeQueryReference reference)
    {
        var method = _symbols.Format(reference.Method.Definition);
        switch (reference.Instruction.Operation)
        {
            case CilOperation.LoadFunction or CilOperation.LoadVirtualFunction:
                return $"makes a delegate or function pointer of {method}";
            case CilOperation.LoadMethodToken:
                return $"loads the method handle of {method}";
        }
        if (reference is not { Call: { } call, Stack: { } stack })
        {
            return $"calls {method}";
        }
        var start = stack.Length - call.ArgumentCount;
        var target = stack[start] switch
        {
            { Kind: AttributeValueKind.Type, Type: { } type } => $" on {AttributeQueryTypeName.Of(type)}",
            { Kind: AttributeValueKind.RuntimeType } => " on a Type known only at run time",
            { Kind: AttributeValueKind.Assembly, Assembly: { } assembly } => $" on assembly {assembly.Name}",
            { Kind: AttributeValueKind.Module, Assembly: { } module } => $" on the module of {module.Name}",
            _ => "",
        };
        var filter = call.GenericFilter ??
            (call.FilterArgument is { } index
                ? stack[start + index] is { Kind: AttributeValueKind.Type, Type: { } exact } ? exact : null
                : call.ImplicitFilter);
        return $"calls {method}{target}{(filter is null ? "" : $" with filter {AttributeQueryTypeName.Of(filter)}")}";
    }
}
