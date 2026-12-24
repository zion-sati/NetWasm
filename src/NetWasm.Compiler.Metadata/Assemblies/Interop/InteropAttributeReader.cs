// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

internal sealed class InteropAttributeReader : IInteropAttributeReader
{
    private readonly IAttributeTypeNameReader _names;
    private readonly IJSImportReader _imports;
    private readonly IJSExportReader _exports;
    private readonly IWitNameReader _witNames;
    private readonly IJSMarshalAsReader _marshalAs;
    private readonly IParameterNameReader _parameterNames;
    private readonly INonNullableReader _nonNullable;

    public InteropAttributeReader(
        IAttributeTypeNameReader names,
        IJSImportReader imports,
        IJSExportReader exports,
        IWitNameReader witNames,
        IJSMarshalAsReader marshalAs,
        IParameterNameReader parameterNames,
        INonNullableReader nonNullable)
    {
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));
        _exports = exports ?? throw new ArgumentNullException(nameof(exports));
        _witNames = witNames ?? throw new ArgumentNullException(nameof(witNames));
        _marshalAs = marshalAs ?? throw new ArgumentNullException(nameof(marshalAs));
        _parameterNames = parameterNames ?? throw new ArgumentNullException(nameof(parameterNames));
        _nonNullable = nonNullable ?? throw new ArgumentNullException(nameof(nonNullable));
    }

    public InteropDeclarations Read(MetadataReader reader, MethodDefinition method, EntityKey key, int parameterCount)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var declarations = new InteropDeclarations();
        foreach (var handle in method.GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(handle);
            switch (_names.Read(reader, attribute.Constructor))
            {
                case "System.Diagnostics.DebuggerNonUserCodeAttribute":
                    declarations = declarations with { IsGenerated = true };
                    break;
                case "System.Runtime.InteropServices.JavaScript.JSImportAttribute":
                    declarations = declarations with { Import = Import(isPromise: false) };
                    break;
                case "System.Runtime.InteropServices.JavaScript.JSImportPromiseAttribute":
                    declarations = declarations with { Import = Import(isPromise: true) };
                    break;
                case "System.Runtime.InteropServices.JavaScript.JSExportAttribute":
                    Once(declarations.Export, "JSExport");
                    var (nonNullableParameters, nonNullableResult) = _nonNullable.Read(reader, method, parameterCount);
                    declarations = declarations with
                    {
                        Export = _exports.Read(reader, attribute, key) with
                        {
                            ParameterNames = _parameterNames.Read(reader, method, parameterCount),
                            NonNullableParameters = nonNullableParameters,
                            NonNullableResult = nonNullableResult,
                            MarshalAs = _marshalAs.Read(reader, method, parameterCount),
                        },
                    };
                    break;
                case "System.Runtime.InteropServices.WebAssembly.WitImportAttribute":
                    Once(declarations.WitImport, "WitImport");
                    var import = Wit("WitImport");
                    declarations = declarations with { WitImport = new(import.InterfaceName, import.FunctionName) };
                    break;
                case "System.Runtime.InteropServices.WebAssembly.ComponentBuiltInAttribute":
                    Once(declarations.WitImport, "WitImport or ComponentBuiltIn");
                    var builtIn = Wit("ComponentBuiltIn");
                    declarations = declarations with
                    {
                        WitImport = new(builtIn.InterfaceName, builtIn.FunctionName) { IsCanonicalBuiltIn = true },
                    };
                    break;
                case "System.Runtime.InteropServices.WebAssembly.ComponentExportAttribute":
                    Once(declarations.WitExport, "WitExport or ComponentExport");
                    declarations = declarations with
                    {
                        WitExport = new(string.Empty, Wit("ComponentExport").FunctionName) { IsComponentLift = true },
                    };
                    break;
                case "System.Runtime.InteropServices.WebAssembly.WitExportAttribute":
                    Once(declarations.WitExport, "WitExport");
                    var export = Wit("WitExport");
                    declarations = declarations with { WitExport = new(export.InterfaceName, export.FunctionName) };
                    break;
                case "System.Runtime.InteropServices.WebAssembly.WitPostReturnAttribute":
                    Once(declarations.WitPostReturn, "WitPostReturn");
                    var postReturn = Wit("WitPostReturn");
                    declarations = declarations with { WitPostReturn = new(postReturn.InterfaceName, postReturn.FunctionName) };
                    break;
            }

            InteropImportDeclaration Import(bool isPromise)
            {
                Once(declarations.Import, "JSImport");
                return _imports.Read(reader, attribute, key) with
                {
                    IsPromise = isPromise,
                    MarshalAs = _marshalAs.Read(reader, method, parameterCount),
                };
            }

            (string InterfaceName, string FunctionName) Wit(string declaration) => _witNames.Read(reader, attribute, key, declaration);
        }
        return declarations;

        void Once(object? declared, string names)
        {
            if (declared is not null) throw InteropDeclarations.Invalid(key, $"multiple {names} attributes are not supported");
        }
    }
}
