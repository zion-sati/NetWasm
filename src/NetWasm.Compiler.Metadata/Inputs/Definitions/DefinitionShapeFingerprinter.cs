// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Types;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class DefinitionShapeFingerprinter : IDefinitionShapeFingerprinter
{
    private readonly IValueTypeBaseChecker _valueTypes;
    private readonly IExtensionMarkFinder _extensions;

    public DefinitionShapeFingerprinter(IValueTypeBaseChecker valueTypes, IExtensionMarkFinder extensions)
    {
        _valueTypes = valueTypes ?? throw new ArgumentNullException(nameof(valueTypes));
        _extensions = extensions ?? throw new ArgumentNullException(nameof(extensions));
    }

    public ShapeFingerprint Fingerprint(MetadataReader reader, EntityHandle definition, ShapeHash hash)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(hash);
        switch (definition.Kind)
        {
            case HandleKind.TypeDefinition:
                Type(reader, reader.GetTypeDefinition((TypeDefinitionHandle)definition), hash);
                break;
            case HandleKind.FieldDefinition:
                Field(reader.GetFieldDefinition((FieldDefinitionHandle)definition), hash);
                break;
            case HandleKind.MethodDefinition:
                Method(reader, reader.GetMethodDefinition((MethodDefinitionHandle)definition), hash);
                break;
            case HandleKind.PropertyDefinition:
                Property(reader.GetPropertyDefinition((PropertyDefinitionHandle)definition), hash);
                break;
            case HandleKind.EventDefinition:
                Event(reader.GetEventDefinition((EventDefinitionHandle)definition), hash);
                break;
            default:
                throw new ArgumentException($"A {definition.Kind} is no definition.", nameof(definition));
        }
        return hash.Finish();
    }

    private void Type(MetadataReader reader, TypeDefinition type, ShapeHash hash)
    {
        hash.Int((int)type.Attributes);
        hash.Token(type.BaseType);
        hash.Token(type.GetDeclaringType());
        var layout = type.GetLayout();
        hash.Int(layout.PackingSize);
        hash.Int(layout.Size);
        // An object has its type's number and no table of methods, so an override may come and go (KeptDefinition.IsVirtual). But callers know
        // which method of a struct answers, what implements an interface may have no answer for a new method of it, and only an object made
        // with a finalizer is registered for it. Code that uses the type was compiled with or without a call of its static constructor, except
        // of one that only an access to a static field runs. The module's own type has none until the first module initializer. The fields
        // its objects hold are ObjectFieldFingerprinter's.
        var runsAnywhere = (type.Attributes & TypeAttributes.BeforeFieldInit) == 0;
        var isFixed = (type.Attributes & TypeAttributes.Interface) != 0 || _valueTypes.Check(reader, type.BaseType);
        foreach (var handle in type.GetMethods())
        {
            var method = reader.GetMethodDefinition(handle);
            if ((method.Attributes & MethodAttributes.Virtual) != 0 && (isFixed || reader.StringComparer.Equals(method.Name, "Finalize")) ||
                runsAnywhere && reader.StringComparer.Equals(method.Name, ".cctor"))
            {
                hash.Token(handle);
            }
        }
        hash.Tag(0);
        foreach (var handle in type.GetInterfaceImplementations())
        {
            var implementation = reader.GetInterfaceImplementation(handle);
            hash.Token(implementation.Interface);
            hash.Attributes(implementation.GetCustomAttributes());
        }
        hash.Tag(0);
        foreach (var handle in type.GetMethodImplementations())
        {
            var implementation = reader.GetMethodImplementation(handle);
            hash.Token(implementation.MethodBody);
            hash.Token(implementation.MethodDeclaration);
        }
        hash.Tag(0);
        hash.GenericParameters(type.GetGenericParameters());
        // The class's first extension method brings the mark and its last takes it along, which only code that lists its attributes can tell.
        hash.Attributes(type.GetCustomAttributes(), annotation: _extensions.Find(reader, type.GetCustomAttributes()));
        hash.Security(type.GetDeclarativeSecurityAttributes());
    }

    private static void Field(FieldDefinition field, ShapeHash hash)
    {
        hash.Token(field.GetDeclaringType());
        hash.Int((int)field.Attributes);
        hash.Signature(field.Signature);
        hash.Int(field.GetOffset());
        hash.Constant(field.GetDefaultValue());
        hash.Blob(field.GetMarshallingDescriptor());
        hash.Attributes(field.GetCustomAttributes());
    }

    private static void Method(MetadataReader reader, MethodDefinition method, ShapeHash hash)
    {
        hash.Token(method.GetDeclaringType());
        hash.Int((int)method.Attributes);
        hash.Int((int)method.ImplAttributes);
        hash.Signature(method.Signature);
        var import = method.GetImport();
        hash.Int((int)import.Attributes);
        hash.String(import.Name);
        hash.Token(import.Module);
        foreach (var handle in method.GetParameters())
        {
            var parameter = reader.GetParameter(handle);
            hash.Int((int)parameter.Attributes);
            hash.Int(parameter.SequenceNumber);
            hash.String(parameter.Name);
            hash.Constant(parameter.GetDefaultValue());
            hash.Blob(parameter.GetMarshallingDescriptor());
            hash.Attributes(parameter.GetCustomAttributes());
        }
        hash.Tag(0);
        hash.GenericParameters(method.GetGenericParameters());
        hash.Attributes(method.GetCustomAttributes());
        hash.Security(method.GetDeclarativeSecurityAttributes());
    }

    private static void Property(PropertyDefinition property, ShapeHash hash)
    {
        hash.Token(property.GetDeclaringType());
        hash.Int((int)property.Attributes);
        hash.Signature(property.Signature);
        var accessors = property.GetAccessors();
        hash.Token(accessors.Getter);
        hash.Token(accessors.Setter);
        foreach (var other in accessors.Others) hash.Token(other);
        hash.Tag(0);
        hash.Constant(property.GetDefaultValue());
        hash.Attributes(property.GetCustomAttributes());
    }

    private static void Event(EventDefinition @event, ShapeHash hash)
    {
        hash.Token(@event.GetDeclaringType());
        hash.Int((int)@event.Attributes);
        hash.Token(@event.Type);
        var accessors = @event.GetAccessors();
        hash.Token(accessors.Adder);
        hash.Token(accessors.Remover);
        hash.Token(accessors.Raiser);
        foreach (var other in accessors.Others) hash.Token(other);
        hash.Tag(0);
        hash.Attributes(@event.GetCustomAttributes());
    }
}
