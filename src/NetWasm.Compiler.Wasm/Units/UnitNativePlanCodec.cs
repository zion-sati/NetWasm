// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

// The native part of a compile's kept plans: its native imports, the lowerings and trampolines of its unmanaged
// calls, and its native callbacks. A method's declaration is not written: the method's metadata gives it again, and
// a changed declaration changes the assembly's shape, which stops a replay before it reads these.
internal static class UnitNativePlanCodec
{
    public static void Write(UnitModelWriter writer, NativeImportPlan imports, NativeCallbackPlan callbacks)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(imports);
        ArgumentNullException.ThrowIfNull(callbacks);
        writer.Int(imports.Methods.Length);
        foreach (var import in imports.Methods)
        {
            writer.Method(import.Method);
            Signature(writer, import.Abi.Lowering);
            writer.Import(import.Import);
        }
        writer.Int(imports.CallSites.Trampolines.Length);
        foreach (var trampoline in imports.CallSites.Trampolines)
        {
            writer.String(trampoline.Symbol);
            writer.FunctionType(trampoline.Type);
            writer.Int(trampoline.Index.Value);
            writer.String(trampoline.DelegateStubFinder);
        }
        writer.Int(imports.CallSites.BySignature.Count);
        foreach (var (key, site) in imports.CallSites.BySignature.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.String(key);
            Signature(writer, site.Lowering);
            writer.String(site.Trampoline.Symbol);
        }
        writer.Int(callbacks.Methods.Length);
        foreach (var callback in callbacks.Methods)
        {
            writer.Method(callback.Method);
            Signature(writer, callback.Abi);
            writer.String(callback.NativeSymbol);
            writer.String(callback.RuntimeImportSymbol);
            writer.String(callback.ThunkExportName);
            writer.String(callback.GetterName);
            writer.Int(callback.GetterIndex?.Value ?? -1);
        }
    }

    public static (NativeImportPlan Imports, NativeCallbackPlan Callbacks) Read(UnitModelReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var methods = ImmutableArray.CreateBuilder<NativeMethodImport>();
        for (var count = reader.Int(); count > 0; count--)
        {
            var method = reader.Method();
            var lowering = Signature(reader);
            methods.Add(new(method, new(method.Definition.NativeImport!, lowering), reader.Import()));
        }
        var trampolines = ImmutableArray.CreateBuilder<NativeCallTrampoline>();
        for (var count = reader.Int(); count > 0; count--)
        {
            var symbol = reader.String()!;
            var type = reader.FunctionType();
            trampolines.Add(new(symbol, type, new(reader.Int())) { DelegateStubFinder = reader.String() });
        }
        var bySymbol = trampolines.ToDictionary(trampoline => trampoline.Symbol, StringComparer.Ordinal);
        var sites = ImmutableDictionary.CreateBuilder<string, NativeCallSiteLowering>();
        for (var count = reader.Int(); count > 0; count--)
        {
            var key = reader.String()!;
            var lowering = Signature(reader);
            sites.Add(key, new(lowering, bySymbol[reader.String()!]));
        }
        var callbacks = ImmutableArray.CreateBuilder<NativeCallbackMethodPlan>();
        for (var count = reader.Int(); count > 0; count--)
        {
            callbacks.Add(new(reader.Method(), Signature(reader), reader.String()!, reader.String()!, reader.String()!,
                reader.String(), reader.Int() is var getter and >= 0 ? new WasmFunctionIndex(getter) : null));
        }
        return (new(methods.ToImmutable()) { CallSites = new(trampolines.ToImmutable(), sites.ToImmutable()) },
            new(callbacks.ToImmutable()));
    }

    private static void Signature(UnitModelWriter writer, NativeAbiSignaturePlan plan)
    {
        writer.Signature(plan.LogicalSignature);
        writer.Signature(plan.PhysicalSignature);
        writer.Int(plan.Parameters.Length);
        foreach (var parameter in plan.Parameters)
        {
            writer.Int(parameter.LogicalIndex);
            writer.Int(parameter.PhysicalIndex ?? -1);
            Value(writer, parameter.Value);
        }
        Value(writer, plan.Result);
        writer.Int(plan.HiddenResultParameterIndex ?? -1);
    }

    private static NativeAbiSignaturePlan Signature(UnitModelReader reader)
    {
        var logical = reader.Signature();
        var physical = reader.Signature();
        var parameters = ImmutableArray.CreateBuilder<NativeAbiParameterPlan>();
        for (var count = reader.Int(); count > 0; count--) parameters.Add(new(reader.Int(), Index(reader), Value(reader)));
        return new(logical, physical, parameters.ToImmutable(), Value(reader), Index(reader));
    }

    private static int? Index(UnitModelReader reader) => reader.Int() is var index and >= 0 ? index : null;

    private static void Value(UnitModelWriter writer, NativeAbiValuePlan value)
    {
        writer.Byte((byte)value.Kind);
        writer.Type(value.LogicalType);
        writer.Type(value.PhysicalType);
        writer.Int(value.Size);
        writer.Int(value.Alignment);
        writer.Type(value.ScalarStorageType);
        writer.Int(value.ScalarOffset);
    }

    private static NativeAbiValuePlan Value(UnitModelReader reader) => new((NativeAbiValueKind)reader.Byte(), reader.Type()!,
        reader.Type(), reader.Int(), reader.Int(), reader.Type(), reader.Int());
}
