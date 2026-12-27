// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;

namespace NetWasm.FastEdits.Outlines;

/// <summary>Writes what an assembly defines, one line for each definition.</summary>
internal sealed class DefinitionWriter(MetadataReader reader, MetadataNames names)
{
    private readonly ImmutableArray<string>.Builder _lines = ImmutableArray.CreateBuilder<string>();
    private int _attributes;

    public ImmutableArray<string> Write()
    {
        var assembly = reader.GetAssemblyDefinition();
        Add($"assembly {assembly.GetAssemblyName().FullName} {assembly.Flags}", assembly.GetCustomAttributes());
        Add("module", reader.GetModuleDefinition().GetCustomAttributes());
        AddSecurity(assembly.GetDeclarativeSecurityAttributes());
        foreach (var handle in reader.ManifestResources)
        {
            var resource = reader.GetManifestResource(handle);
            Add($"resource {reader.GetString(resource.Name)} {resource.Attributes} {resource.Implementation.Kind}", resource.GetCustomAttributes());
        }
        foreach (var handle in reader.ExportedTypes)
        {
            var type = reader.GetExportedType(handle);
            Add($"exported {reader.GetString(type.Namespace)}.{reader.GetString(type.Name)} {type.Attributes} {type.Implementation.Kind}", type.GetCustomAttributes());
        }
        foreach (var handle in reader.TypeDefinitions) AddType(handle);
        // Whatever else may have one, a definition is not written down that this class does not know.
        if (_attributes != reader.CustomAttributes.Count) throw new BuildNeededException("The assembly has an attribute in an unknown place.");
        return _lines.ToImmutable();
    }

    private void AddType(TypeDefinitionHandle handle)
    {
        var type = reader.GetTypeDefinition(handle);
        var layout = type.GetLayout();
        Add($"type {names.Name(handle)} {type.Attributes} : {(type.BaseType.IsNil ? "" : names.Name(type.BaseType))} {layout.PackingSize} {layout.Size}", type.GetCustomAttributes());
        AddSecurity(type.GetDeclarativeSecurityAttributes());
        AddGenericParameters(type.GetGenericParameters());
        foreach (var implementation in type.GetInterfaceImplementations().Select(reader.GetInterfaceImplementation))
            Add($"  implements {names.Name(implementation.Interface)}", implementation.GetCustomAttributes());
        foreach (var implementation in type.GetMethodImplementations().Select(reader.GetMethodImplementation))
            _lines.Add($"  {names.Name(implementation.MethodBody)} overrides {names.Name(implementation.MethodDeclaration)}");
        foreach (var field in type.GetFields()) AddField(field);
        foreach (var method in type.GetMethods()) AddMethod(method);
        foreach (var property in type.GetProperties().Select(reader.GetPropertyDefinition))
        {
            var accessors = property.GetAccessors();
            Add($"  property {reader.GetString(property.Name)} {property.Attributes} {SignatureNames.Name(property.DecodeSignature(names.Signatures, null))} {Constant(property.GetDefaultValue())} {Accessors([accessors.Getter, accessors.Setter])}", property.GetCustomAttributes());
        }
        foreach (var one in type.GetEvents().Select(reader.GetEventDefinition))
        {
            var accessors = one.GetAccessors();
            Add($"  event {reader.GetString(one.Name)} {one.Attributes} {names.Name(one.Type)} {Accessors([accessors.Adder, accessors.Remover, accessors.Raiser])}", one.GetCustomAttributes());
        }
    }

    private void AddField(FieldDefinitionHandle handle)
    {
        var field = reader.GetFieldDefinition(handle);
        // The C# compiler names a field with data after a hash of the data.
        Add($"  field {names.Name(handle)} {field.Attributes} {Constant(field.GetDefaultValue())} {field.GetOffset()} {Blob(field.GetMarshallingDescriptor())}", field.GetCustomAttributes());
    }

    private void AddMethod(MethodDefinitionHandle handle)
    {
        var method = reader.GetMethodDefinition(handle);
        var import = "";
        if (method.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
        {
            var target = method.GetImport();
            import = $"{reader.GetString(reader.GetModuleReference(target.Module).Name)}!{reader.GetString(target.Name)} {target.Attributes}";
        }
        Add($"  method {names.Name(handle)} {method.Attributes} {method.ImplAttributes} {(method.RelativeVirtualAddress == 0 ? "no body" : "")} {import}", method.GetCustomAttributes());
        AddSecurity(method.GetDeclarativeSecurityAttributes());
        AddGenericParameters(method.GetGenericParameters());
        foreach (var parameter in method.GetParameters().Select(reader.GetParameter))
            Add($"    parameter {parameter.SequenceNumber} {reader.GetString(parameter.Name)} {parameter.Attributes} {Constant(parameter.GetDefaultValue())} {Blob(parameter.GetMarshallingDescriptor())}", parameter.GetCustomAttributes());
    }

    private void AddGenericParameters(GenericParameterHandleCollection parameters)
    {
        foreach (var parameter in parameters.Select(reader.GetGenericParameter))
        {
            Add($"    generic {parameter.Index} {reader.GetString(parameter.Name)} {parameter.Attributes}", parameter.GetCustomAttributes());
            foreach (var constraint in parameter.GetConstraints().Select(reader.GetGenericParameterConstraint))
                Add($"      constraint {names.Name(constraint.Type)}", constraint.GetCustomAttributes());
        }
    }

    private void AddSecurity(DeclarativeSecurityAttributeHandleCollection attributes)
    {
        foreach (var attribute in attributes.Select(reader.GetDeclarativeSecurityAttribute))
            _lines.Add($"    security {attribute.Action} {Blob(attribute.PermissionSet)}");
    }

    private void Add(string definition, CustomAttributeHandleCollection attributes)
    {
        _lines.Add(definition);
        foreach (var attribute in attributes.Select(reader.GetCustomAttribute))
        {
            _attributes++;
            _lines.Add($"    attribute {names.Name(attribute.Constructor)} {Blob(attribute.Value)}");
        }
    }

    private string Accessors(ImmutableArray<MethodDefinitionHandle> methods) =>
        string.Join(' ', methods.Select(method => method.IsNil ? "-" : names.Name(method)));

    private string Constant(ConstantHandle handle)
    {
        if (handle.IsNil) return "";
        var constant = reader.GetConstant(handle);
        return $"= {constant.TypeCode} {Blob(constant.Value)}";
    }

    private string Blob(BlobHandle handle) => handle.IsNil ? "" : Convert.ToHexString(reader.GetBlobBytes(handle));
}
