// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// [UnmanagedFunctionPointer] on the delegate type gives what DllImport's fields give an import: the calling convention,
// CharSet and SetLastError. [In], [Out] and [MarshalAs] are on Invoke's own parameters, as on an import's.
internal sealed class NativeDelegateDeclarationReader : INativeDelegateDeclarationReader
{
    private const string Attribute = "System.Runtime.InteropServices.UnmanagedFunctionPointerAttribute";

    private readonly IAttributeFinder _attributes;
    private readonly INativeParameterFactsReader _parameters;

    public NativeDelegateDeclarationReader(IAttributeFinder attributes, INativeParameterFactsReader parameters)
    {
        _attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
        _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    }

    public NativeImportDeclaration Read(MetadataReader metadata, MethodDefinition invoke, int parameterCount)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var facts = _parameters.Read(metadata, invoke, parameterCount);
        var type = metadata.GetTypeDefinition(invoke.GetDeclaringType());
        var (attributes, unsupported) = _attributes.Find(metadata, type.GetCustomAttributes(), Attribute) is { } attribute
            ? Declared(attribute)
            : (MethodImportAttributes.CallingConventionWinApi, null);
        return new(string.Empty, string.Empty, attributes, IsVarArg: false, facts.HasMarshalling, unsupported)
        {
            ParameterFlows = facts.Flows,
            MarshalAs = facts.MarshalAs,
        };
    }

    private static (MethodImportAttributes Attributes, string? Unsupported) Declared(CustomAttribute attribute)
    {
        var value = attribute.DecodeValue(new CustomAttributeTypeNameProvider());
        var convention = (CallingConvention)(int)value.FixedArguments[0].Value!;
        // Every other convention is the C ABI, as on an import (NativeDeclarationValidator).
        var unsupported = convention is CallingConvention.Winapi or CallingConvention.Cdecl or CallingConvention.StdCall or
            CallingConvention.ThisCall ? null : $"calling convention '{convention}' is not supported";
        var attributes = MethodImportAttributes.CallingConventionWinApi;
        foreach (var argument in value.NamedArguments)
        {
            attributes |= (argument.Name, argument.Value) switch
            {
                ("CharSet", (int)CharSet.Unicode) => MethodImportAttributes.CharSetUnicode,
                ("CharSet", (int)CharSet.Auto) => MethodImportAttributes.CharSetAuto,
                ("SetLastError", true) => MethodImportAttributes.SetLastError,
                _ => MethodImportAttributes.None,
            };
        }
        return (attributes, unsupported);
    }
}
