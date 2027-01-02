// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

// CoreLib's members of conversion stubs, made of their names alone, and a stub's elements written one per line.
internal static class ConversionStubs
{
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly MetadataCompilationSnapshot Snapshot = new([], CoreLib, [], [], []);

    private static readonly (string Type, string[] Methods)[] Types =
    [
        ("System.Runtime.InteropServices.Marshal",
            ["StringToCoTaskMemUni", "FreeCoTaskMem", "PtrToStringUni",
                "GetFunctionPointerForDelegate", "GetDelegateForFunctionPointer"]),
        ("System.Runtime.InteropServices.NativeUtf8String", ["StringToCoTaskMemUTF8", "PtrToStringUTF8"]),
        ("System.Runtime.InteropServices.MemoryMarshal", ["GetArrayDataReference"]),
        ("System.GC", ["KeepAlive"]),
        ("System.StubHelpers.StubHelpers",
            ["ConvertArraySpaceToNative", "ConvertArrayContentsToUnmanaged", "ConvertArrayContentsToManaged", "ClearArrayNative",
                "FreeArrayContents", "AllocateSpaceForUnmanagedElements", "SafeHandleAddRef", "SafeHandleRelease"]),
        ("System.String", ["GetPinnableReference"]),
        ("System.Runtime.InteropServices.HandleRef", ["get_Handle", "get_Wrapper"]),
        ("System.Runtime.InteropServices.SafeHandle", []),
        ("System.Runtime.InteropServices.CriticalHandle", []),
        ("System.StubHelpers.StringBuilderMarshaler",
            ["ConvertToNativeUni", "ConvertToNativeUtf8", "ConvertToManagedUni", "ConvertToManagedUtf8", "ConvertToManagedAnsi"]),
        ("System.StubHelpers.BlittableArrayMarshaler`1", []),
        ("System.StubHelpers.BoolMarshaler`1", []),
        ("System.StubHelpers.AnsiCharArrayMarshaler", []),
        ("System.StubHelpers.AnsiCharMarshaler", ["ConvertToNative", "ConvertToManaged"]),
        ("System.StubHelpers.LPSTRArrayElementMarshaler", []),
        ("System.StubHelpers.LPWSTRMarshaler", []),
    ];

    public static NativeMarshallingMembers Members()
    {
        var source = new NamedMembers();
        return new(source, Snapshot, Finder(source), source);
    }

    public static NativeArrayMethodResolver Arrays()
    {
        var source = new NamedMembers();
        return new(Finder(source), source, Snapshot);
    }

    public static NativeStringBuilderMethodResolver StringBuilders() => new(Finder(new NamedMembers()));

    private static NativeMarshallingMethodFinder Finder(NamedMembers source) => new(source, Snapshot, source);

    // Each element as one line: a call as its method and type arguments, a local by its place in the stream's list, a
    // label by the order it is first named in.
    public static string[] Lines(NativeArgumentStreams streams, ImmutableArray<CilBodyElement> elements) =>
        Lines(streams.Locals, elements);

    public static string[] Lines(NativeResultStreams streams, ImmutableArray<CilBodyElement> elements) =>
        Lines(streams.Locals, elements);

    private static string[] Lines(ImmutableArray<CilBodyLocal> locals, ImmutableArray<CilBodyElement> elements)
    {
        var labels = new List<CilBodyLabel>();
        string Label(CilBodyLabel label)
        {
            if (!labels.Contains(label)) labels.Add(label);
            return $"L{labels.IndexOf(label)}";
        }
        return [.. elements.Select(element => element switch
        {
            CilBodyElement.LocalInstruction local => $"{local.Operation} {locals.IndexOf(local.Local)}",
            CilBodyElement.Branch branch => $"{branch.Operation} {Label(branch.Target)}",
            CilBodyElement.Mark mark => $"{Label(mark.Label)}:",
            CilBodyElement.Instruction { Operand: CilOperand.MethodInstance call } => Call(call.Value),
            CilBodyElement.Instruction { Operand: CilOperand.Index index } instruction => $"{instruction.Operation} {index.Value}",
            CilBodyElement.Instruction { Operand: CilOperand.ConstantI4 constant } instruction =>
                $"{instruction.Operation} {constant.Value}",
            CilBodyElement.Instruction { Operand: CilOperand.TypeIdentity type } instruction =>
                $"{instruction.Operation} {type.Value.CanonicalName}",
            CilBodyElement.Instruction instruction => $"{instruction.Operation}",
            _ => throw new InvalidOperationException($"{element} has no line."),
        })];
    }

    public static string Call(MethodInstanceModel method) => method.Definition.Name + (method.MethodArguments.IsEmpty
        ? ""
        : $"<{string.Join(", ", method.MethodArguments.Select(Name))}>");

    private static string Name(CliTypeIdentity type) => type.Shape switch
    {
        CliTypeShape.Primitive => type.CanonicalName["primitive:".Length..],
        CliTypeShape.GenericInstantiation => $"{Simple(type)}<{string.Join(", ", type.TypeArguments.Select(Name))}>",
        _ => Simple(type),
    };

    private static string Simple(CliTypeIdentity type) => (type.FullName ?? type.ElementType!.FullName!).Split('.')[^1];

    private sealed class NamedMembers : ITypeFinderFactory, ITypeFinder, IMethodRepository, IFieldRepository
    {
        private static readonly EntityKey OtherField = new(CoreLib, 0x04000001);
        private readonly Dictionary<string, TypeDefinitionModel> _types = [];
        private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = [];

        public NamedMembers()
        {
            foreach (var (name, methods) in Types)
            {
                var key = new EntityKey(CoreLib, 0x02000001 + _types.Count);
                var keys = ImmutableArray.CreateBuilder<EntityKey>();
                foreach (var method in methods)
                {
                    var methodKey = new EntityKey(CoreLib, 0x06000001 + _methods.Count);
                    _methods.Add(methodKey, new(methodKey, key, method, true, new(CliValueKind.Void, [CliValueKind.NativeInt]), 0)
                    {
                        GenericArity = method.EndsWith("ForDelegate", StringComparison.Ordinal) || method.StartsWith("GetDelegate", StringComparison.Ordinal) ? 1 : 0,
                    });
                    keys.Add(methodKey);
                }
                var dot = name.LastIndexOf('.');
                ImmutableArray<EntityKey> fields = name.EndsWith("Handle", StringComparison.Ordinal)
                    ? [OtherField, new(CoreLib, key.MetadataToken)] : [];
                _types.Add(name, new(key, name[..dot], name[(dot + 1)..], false, fields, keys.ToImmutable())
                {
                    GenericArity = name.EndsWith("`1", StringComparison.Ordinal) ? 1 : 0,
                });
            }
        }

        public ITypeFinder Create(MetadataCompilationSnapshot snapshot) => this;

        public TypeDefinitionModel FindType(string fullName, string feature) => _types[fullName];

        public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];

        // A handle family's handle has its type's token; the field before it is another one.
        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, key, key == OtherField ? "_state" : "handle", CliValueKind.NativeInt, false);
    }
}
