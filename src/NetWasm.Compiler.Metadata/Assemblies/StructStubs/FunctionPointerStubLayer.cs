// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// As desktop .NET's IL stub for an unmanaged calli marshals bool, char, string and structs that hold them. The signature
// becomes a stub that takes the call's arguments and then the pointer, which the body reader calls in the calli's place
// (NativeFunctionPointerCall); its token is the signature's with the high bit set. A signature that names generic parameters,
// or conventions the C ABI cannot honor, keeps its calli and the diagnostics that go with it.
internal sealed class FunctionPointerStubLayer : IFunctionPointerStubLayer
{
    // The declaration an unmanaged function pointer stands for: no DllImport attributes, so ANSI chars and strings,
    // BOOL bools, and no [In], [Out] or [MarshalAs], which a function pointer's signature cannot carry.
    private static readonly NativeImportDeclaration Declaration =
        new(string.Empty, string.Empty, MethodImportAttributes.None, IsVarArg: false, HasMarshalling: false,
            UnsupportedCallingConvention: null);

    private readonly INativeStructLayoutPlannerFactory _layouts;
    private readonly INativeMarshallingStubPlanner _stubs;

    public FunctionPointerStubLayer(INativeStructLayoutPlannerFactory layouts, INativeMarshallingStubPlanner stubs)
    {
        _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
        _stubs = stubs ?? throw new ArgumentNullException(nameof(stubs));
    }

    public void Lay(AssemblyDefinitions definitions, int row, INativeStructSource structs)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(structs);
        var handle = MetadataTokens.StandaloneSignatureHandle(row);
        var standalone = definitions.Reader.GetStandaloneSignature(handle);
        // Besides calli and locals signatures the table holds field signatures, which compilers leave for the
        // constants a Windows PDB describes and StandaloneSignature.GetKind refuses; the header alone says a method's.
        var blob = definitions.Reader.GetBlobReader(standalone.Signature);
        if (blob.ReadSignatureHeader().Kind != SignatureKind.Method) return;
        var decoded = standalone.DecodeMethodSignature(definitions.Signatures, genericContext: null);
        if (!UnmanagedCallingConventions.IsUnmanagedHeader((byte)decoded.Header.CallingConvention)) return;
        var returnType = decoded.ReturnType;
        var conventions = new List<string?>();
        while (returnType.Shape == CliTypeShape.Modified)
        {
            if (!returnType.IsRequiredModifier) conventions.Add(returnType.CustomModifier!.FullName);
            returnType = returnType.ElementType!;
        }
        var signature = new MethodSignatureModel(returnType, decoded.ParameterTypes);
        if (decoded.Header.CallingConvention == SignatureCallingConvention.Unmanaged &&
            UnmanagedCallingConventions.Unsupported(conventions) is not null ||
            returnType.ContainsGenericParameters || decoded.ParameterTypes.Any(type => type.ContainsGenericParameters) ||
            NativeSignature(signature, structs) is not { } native)
        {
            return;
        }
        var token = NativeMarshallingStubSignature.NativeMethodToken(MetadataTokens.GetToken(handle));
        var key = new EntityKey(definitions.Identity, token);
        var module = new EntityKey(definitions.Identity, MetadataTokens.GetToken(MetadataTokens.TypeDefinitionHandle(1)));
        definitions.Methods[token] = new MethodDefinitionModel(key, module, $"<calli>{row:x}", IsStatic: true,
            new MethodSignatureModel(returnType, [.. decoded.ParameterTypes, CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)]),
            RelativeVirtualAddress: 0)
        {
            NativeMarshallingStub = new(key) { FunctionPointer = new(native, Declaration) },
            IsStackTraceHidden = true,
        };
    }

    private MethodSignatureModel? NativeSignature(MethodSignatureModel signature, INativeStructSource structs)
    {
        var layouts = _layouts.Create(structs);
        return _stubs.Plan(signature, Declaration, layouts);
    }
}
