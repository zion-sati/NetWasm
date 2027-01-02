// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// Writes the compiler's models structurally, so a later compile can rebuild them through
/// the same factories that built them: a type identity by its shape and parts (a named type
/// by assembly, namespace and name), a method or field instance by its definition's key, its
/// declaring type and its arguments. An identity written twice is written once and referred
/// to after, so equal models encode alike however many instances the compile made of them.
/// </summary>
internal sealed class UnitModelWriter
{
    // A rented writer keeps the capacity earlier encodings on its thread grew it to, up to these.
    private const int KeptBytes = 1 << 20;
    private const int KeptTypes = 1024;
    // Spare writers kept for each thread, one for each level an encoding nests to: an answer, and a list inside it that
    // a cache encodes alone.
    private const int KeptSpares = 4;

    [ThreadStatic]
    private static UnitModelWriter?[]? t_spares;

    [ThreadStatic]
    private static int t_spareCount;

    private ArrayBufferWriter<byte> _bytes;
    private Dictionary<CliTypeIdentity, int> _types = new(UnitTypeComparer.Instance);
    private readonly List<UnitEncodedNumber> _numbers = [];
    private readonly IUnitStringWriter _strings;
    private readonly IUnitWriterRoom _room;

    internal UnitModelWriter() : this(UnitWholeStringWriter.Instance, UnitGrowingRoom.Instance, 256)
    {
    }

    internal UnitModelWriter(IUnitStringWriter strings, IUnitWriterRoom room, int capacity)
    {
        _strings = strings ?? throw new ArgumentNullException(nameof(strings));
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _bytes = new(capacity);
    }

    // An empty writer for one encoding on this thread: a new writer for every answer grew a new buffer and type table
    // each time, about 20 GB of the issue-253 three-app's O0 emission. An encoding inside another rents its own, and
    // the thread keeps a spare for that level too: keeping one spare, every list a cache encoded alone grew a new
    // writer.
    internal static UnitModelWriter Rent()
    {
        if (t_spareCount == 0) return new();
        var spares = t_spares!;
        var writer = spares[--t_spareCount]!;
        spares[t_spareCount] = null;
        return writer;
    }

    // Takes back a rented writer, emptied, for the thread's next encoding.
    internal static void Return(UnitModelWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (writer._bytes.Capacity > KeptBytes)
            writer._bytes = new(256);
        else
            writer._bytes.ResetWrittenCount();
        // Clearing a table costs its capacity, so a large one is dropped rather than cleared for every later answer.
        if (writer._types.Capacity > KeptTypes)
            writer._types = new(UnitTypeComparer.Instance);
        else
            writer._types.Clear();
        writer.Shared = default;
        writer._numbers.Clear();
        var spares = t_spares ??= new UnitModelWriter?[KeptSpares];
        if (t_spareCount < spares.Length) spares[t_spareCount++] = writer;
    }

    // Without the shared list, which follows it.
    internal byte[] ToArray() => _bytes.WrittenSpan.ToArray();

    // The list the encoding ends in, which others may share; empty without one.
    internal ReadOnlyMemory<byte> Shared { get; private set; }

    // Where the encoding holds numbers of the program.
    internal ImmutableArray<UnitEncodedNumber> Numbers => [.. _numbers];

    // The bytes written so far.
    internal int Length => _bytes.WrittenCount;

    // The next bytes, for the caller to fill.
    internal Span<byte> Claim(int count)
    {
        if (_bytes.FreeCapacity < count) _room.Make(_bytes);
        var claimed = _bytes.GetSpan(count)[..count];
        _bytes.Advance(count);
        return claimed;
    }

    // Leaves the last bytes to the room.
    internal void Finish() => _room.Make(_bytes);

    internal void Int(int value) => BinaryPrimitives.WriteInt32LittleEndian(Claim(sizeof(int)), value);

    // A number the program may move, so a later compile writes its own in the same place.
    internal void Number(ProgramNumber number)
    {
        _numbers.Add(new(Length, number));
        Int(number.Value);
    }

    internal void Long(long value) => BinaryPrimitives.WriteInt64LittleEndian(Claim(sizeof(long)), value);

    internal void Bool(bool value) => Byte(value ? (byte)1 : (byte)0);

    internal void Byte(byte value) => Claim(1)[0] = value;

    internal void String(string? value)
    {
        if (value is null)
            Int(-1);
        else
            _strings.Write(this, value);
    }

    // Ends the encoding with a list another writer wrote, which others may share: it is not copied, and no length precedes it.
    internal void EndWith(byte[] shared) => Shared = shared;

    // What was written from the start offset on.
    internal ReadOnlySpan<byte> WrittenFrom(int start) => _bytes.WrittenSpan[start..];

    internal void Bytes(ReadOnlySpan<byte> values)
    {
        Int(values.Length);
        values.CopyTo(Claim(values.Length));
    }

    internal void Ints(ImmutableArray<int> values)
    {
        Int(values.IsDefault ? -1 : values.Length);
        if (values.IsDefault) return;
        foreach (var value in values) Int(value);
    }

    internal void Entity(EntityKey key)
    {
        String(key.Assembly.Name);
        Int(key.MetadataToken);
    }

    internal void Type(CliTypeIdentity? type)
    {
        if (type is null)
        {
            Int(-1);
            return;
        }
        if (_types.TryGetValue(type, out var known))
        {
            Int(known);
            return;
        }
        Int(-2);
        Byte((byte)type.Shape);
        switch (type.Shape)
        {
            case CliTypeShape.Primitive:
                String(type.CanonicalName["primitive:".Length..]);
                break;
            case CliTypeShape.Named:
                String(type.Assembly!.Value.Name);
                String(type.FullName);
                break;
            case CliTypeShape.SzArray:
            case CliTypeShape.ManagedByReference:
            case CliTypeShape.UnmanagedPointer:
                Type(type.ElementType);
                break;
            case CliTypeShape.Array:
                Type(type.ElementType);
                Int(type.ArrayRank);
                break;
            case CliTypeShape.GenericInstantiation:
                Type(type.ElementType);
                Types(type.TypeArguments);
                break;
            case CliTypeShape.GenericTypeParameter:
            case CliTypeShape.GenericMethodParameter:
                // A scoped parameter names its owner in its canonical name.
                String(type.CanonicalName.StartsWith("generic-parameter:", StringComparison.Ordinal)
                    ? type.CanonicalName["generic-parameter:".Length..type.CanonicalName.LastIndexOf(':')]
                    : null);
                Int(type.GenericParameterIndex);
                break;
            case CliTypeShape.FunctionPointer:
                var pointer = type.FunctionPointerSignature!;
                Byte(pointer.Header);
                Int(pointer.GenericArity);
                Int(pointer.RequiredParameterCount);
                Signature(pointer.Signature);
                break;
            case CliTypeShape.Modified:
                Type(type.ElementType);
                Type(type.CustomModifier);
                Bool(type.IsRequiredModifier);
                break;
        }
        Bool(type.IsValueType);
        Byte((byte)type.StackKind);
        Type(type.StackStorageType);
        _types[type] = _types.Count;
    }

    internal void Types(ImmutableArray<CliTypeIdentity> types)
    {
        Int(types.IsDefault ? 0 : types.Length);
        if (types.IsDefault) return;
        foreach (var type in types) Type(type);
    }

    internal void Signature(MethodSignatureModel signature)
    {
        Byte((byte)signature.ReturnType);
        Int(signature.ParameterTypes.IsDefault ? 0 : signature.ParameterTypes.Length);
        if (!signature.ParameterTypes.IsDefault)
        {
            foreach (var kind in signature.ParameterTypes) Byte((byte)kind);
        }
        Type(signature.ReturnSignatureType);
        Types(signature.ParameterSignatureTypes);
    }

    internal void Import(WasmFunctionImport import)
    {
        String(import.Module);
        String(import.Name);
        FunctionType(import.Type);
    }

    internal void FunctionType(WasmFunctionType type)
    {
        Int(type.Parameters.Length);
        foreach (var parameter in type.Parameters) Byte((byte)parameter);
        Byte((byte)type.Result);
    }

    internal void Method(MethodInstanceModel method)
    {
        Entity(method.Definition.Key);
        Type(method.DeclaringType);
        Types(method.MethodArguments);
        Signature(method.Signature);
        Bool(method.CreatesOnly);
        Bool(method.ReturnedArguments is not null);
        if (method.ReturnedArguments is { } returned)
        {
            Int(returned.Arguments.Length);
            foreach (var argument in returned.Arguments) Int(argument);
            Types(returned.Values);
            Signature(returned.Signature);
        }
        var known = method.KnownArguments?.Arguments ?? [];
        Int(known.Length);
        foreach (var argument in known)
        {
            Int(argument.Index);
            KnownValue(argument.Value);
        }
    }

    // A known-argument copy's value: its kind, then its parts.
    private void KnownValue(KnownValue value)
    {
        Byte((byte)value.Kind);
        switch (value)
        {
            case KnownExactObject exact:
                Type(exact.Type);
                break;
            case KnownObjectOrNull maybe:
                Type(maybe.Type);
                break;
            case KnownDelegateObject bound:
                Type(bound.Type);
                Method(bound.Method);
                break;
            case KnownInt32 constant:
                Int(constant.Value);
                break;
            case KnownTypeAnswers tests:
                Int(tests.Answers.Length);
                foreach (var answer in tests.Answers)
                {
                    Type(answer.Tested);
                    Byte(answer.Passes ? (byte)1 : (byte)0);
                }
                break;
        }
    }

    internal void Field(FieldInstanceModel field)
    {
        Entity(field.Definition.Key);
        Type(field.DeclaringType);
        Type(field.FieldType);
    }
}

/// <summary>
/// Type identities that rebuild alike: equal canonical names (which spell out the shape and
/// parts) with the same stack kind, value kind and stack storage type, in every part too. Identity
/// equality alone compares canonical names, which a stack kind does not change: an enum named in the
/// metadata of a program that references it has another one than where its definition was read.
/// </summary>
internal sealed class UnitTypeComparer : IEqualityComparer<CliTypeIdentity>
{
    public static UnitTypeComparer Instance { get; } = new();

    public bool Equals(CliTypeIdentity? x, CliTypeIdentity? y) =>
        ReferenceEquals(x, y) ||
        (x is not null && y is not null && x.Equals(y) && x.StackKind == y.StackKind &&
         x.IsValueType == y.IsValueType && Equals(x.StackStorageType, y.StackStorageType) &&
         Equals(x.ElementType, y.ElementType) && Equals(x.CustomModifier, y.CustomModifier) && Equals(x.TypeArguments, y.TypeArguments) &&
         Equals(x.FunctionPointerSignature?.Signature, y.FunctionPointerSignature?.Signature));

    private bool Equals(MethodSignatureModel? x, MethodSignatureModel? y) =>
        ReferenceEquals(x, y) ||
        (x is not null && y is not null && Equals(x.ReturnSignatureType, y.ReturnSignatureType) &&
         Equals(x.ParameterSignatureTypes, y.ParameterSignatureTypes));

    private bool Equals(ImmutableArray<CliTypeIdentity> x, ImmutableArray<CliTypeIdentity> y) =>
        x == y || (!x.IsDefault && !y.IsDefault && x.AsSpan().SequenceEqual(y.AsSpan(), this));

    public int GetHashCode(CliTypeIdentity obj) => obj.GetHashCode();
}

/// <summary>Reads what <see cref="UnitModelWriter"/> wrote, resolving definitions by key.</summary>
internal sealed class UnitModelReader(ReadOnlyMemory<byte> bytes, IUnitByteSource source, IUnitStringReader strings, IMethodRepository methods,
    IFieldRepository fields)
{
    private readonly List<CliTypeIdentity> _types = [];
    private ReadOnlyMemory<byte> _bytes = bytes;
    private int _at;

    internal UnitModelReader(ReadOnlyMemory<byte> bytes, IMethodRepository methods, IFieldRepository fields)
        : this(bytes, UnitWholeByteSource.Instance, UnitWholeStringReader.Instance, methods, fields)
    {
    }

    internal bool AtEnd => !Has(1);

    // Whether so many bytes are left to read.
    private bool Has(int count)
    {
        if (count <= _bytes.Length - _at) return true;
        (_bytes, _at) = (source.Extend(_bytes[_at..], count), 0);
        return count <= _bytes.Length;
    }

    internal ReadOnlySpan<byte> Take(int count) => TakeMemory(count).Span;

    private ReadOnlyMemory<byte> TakeMemory(int count)
    {
        if (count < 0 || !Has(count)) throw new InvalidDataException("A unit value is truncated.");
        var taken = _bytes.Slice(_at, count);
        _at += count;
        return taken;
    }

    internal int Int() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    internal ProgramNumber Number(ProgramNumberKind kind) => new(kind, Int());

    internal long Long() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));

    internal byte Byte() => Take(1)[0];

    internal bool Bool() => Byte() != 0;

    internal string? String() => strings.Read(this);

    internal ReadOnlySpan<byte> Bytes() => Take(Int());

    // The same bytes, for a reader that decodes them later.
    internal ReadOnlyMemory<byte> Section() => TakeMemory(Int());

    internal ImmutableArray<int> Ints()
    {
        var count = Int();
        if (count < 0) return default;
        var values = ImmutableArray.CreateBuilder<int>(count);
        for (var index = 0; index < count; index++) values.Add(Int());
        return values.MoveToImmutable();
    }

    internal EntityKey Entity()
    {
        var assembly = String() ?? throw new InvalidDataException("A unit value names no assembly.");
        return new(new AssemblyIdentity(assembly), Int());
    }

    internal CliTypeIdentity? Type()
    {
        var tag = Int();
        if (tag == -1) return null;
        if (tag >= 0) return tag < _types.Count ? _types[tag] : throw new InvalidDataException("A unit value refers to an unknown type.");
        if (tag != -2) throw new InvalidDataException("A unit value's type is corrupt.");
        var shape = (CliTypeShape)Byte();
        CliTypeIdentity type;
        switch (shape)
        {
            case CliTypeShape.Primitive:
                {
                    var name = String()!;
                    var isValueType = PeekValueType();
                    type = CliTypeIdentity.Primitive(name, PeekStackKind(), isValueType);
                    break;
                }
            case CliTypeShape.Named:
                {
                    // A named type's assembly is always written, its name empty when it has none.
                    var assembly = String() ?? throw new InvalidDataException("A named unit type has no assembly.");
                    var fullName = String() ?? throw new InvalidDataException("A named unit type has no name.");
                    // Namespaces never contain '+'; a nested type's name begins after its namespace.
                    var nested = fullName.IndexOf('+');
                    var dot = (nested < 0 ? fullName : fullName[..nested]).LastIndexOf('.');
                    type = CliTypeIdentity.Named(new AssemblyIdentity(assembly),
                        dot < 0 ? "" : fullName[..dot], dot < 0 ? fullName : fullName[(dot + 1)..], PeekValueType());
                    break;
                }
            case CliTypeShape.SzArray:
                type = CliTypeIdentity.SzArray(Required());
                break;
            case CliTypeShape.ManagedByReference:
                type = CliTypeIdentity.ManagedByReference(Required());
                break;
            case CliTypeShape.UnmanagedPointer:
                type = CliTypeIdentity.UnmanagedPointer(Required());
                break;
            case CliTypeShape.Array:
                {
                    var element = Required();
                    type = CliTypeIdentity.Array(element, Int());
                    break;
                }
            case CliTypeShape.GenericInstantiation:
                {
                    var generic = Required();
                    type = CliTypeIdentity.GenericInstantiation(generic, Types());
                    break;
                }
            case CliTypeShape.GenericTypeParameter:
            case CliTypeShape.GenericMethodParameter:
                {
                    var owner = String();
                    var index = Int();
                    var method = shape == CliTypeShape.GenericMethodParameter;
                    type = owner is null
                        ? CliTypeIdentity.GenericParameter(method, index)
                        : CliTypeIdentity.ScopedGenericParameter(owner, method, index);
                    break;
                }
            case CliTypeShape.FunctionPointer:
                {
                    var header = Byte();
                    var arity = Int();
                    var required = Int();
                    type = CliTypeIdentity.FunctionPointer(new(header, arity, required, Signature()));
                    break;
                }
            case CliTypeShape.Modified:
                {
                    var element = Required();
                    var modifier = Required();
                    type = CliTypeIdentity.Modified(element, modifier, Bool());
                    break;
                }
            default:
                throw new InvalidDataException($"A unit type has an unknown shape {(int)shape}.");
        }
        var isValue = Bool();
        var kind = (CliValueKind)Byte();
        var storage = Type();
        if (type.IsValueType != isValue)
            throw new InvalidDataException($"A unit type {type.CanonicalName} no longer has its value kind.");
        if (storage is not null && !Equals(type.StackStorageType, storage)) type = type.WithStackStorageType(storage);
        if (type.StackKind != kind) type = type.WithStackKind(kind);
        _types.Add(type);
        return type;
    }

    // Every type ends with its value kind and stack kind. A primitive's and a named type's
    // factories take them, and nothing of these shapes comes between their name and them.
    private bool PeekValueType() =>
        Has(1) ? _bytes.Span[_at] != 0 : throw new InvalidDataException("A unit value is truncated.");

    private CliValueKind PeekStackKind() =>
        Has(2) ? (CliValueKind)_bytes.Span[_at + 1] : throw new InvalidDataException("A unit value is truncated.");

    private CliTypeIdentity Required() => Type() ?? throw new InvalidDataException("A unit type lacks a part.");

    internal ImmutableArray<CliTypeIdentity> Types()
    {
        var count = Int();
        if (count == 0) return [];
        var types = ImmutableArray.CreateBuilder<CliTypeIdentity>(count);
        for (var index = 0; index < count; index++) types.Add(Required());
        return types.MoveToImmutable();
    }

    internal MethodSignatureModel Signature()
    {
        var returnKind = (CliValueKind)Byte();
        var count = Int();
        ImmutableArray<CliValueKind> parameterKinds = [];
        if (count != 0)
        {
            var builder = ImmutableArray.CreateBuilder<CliValueKind>(count);
            for (var index = 0; index < count; index++) builder.Add((CliValueKind)Byte());
            parameterKinds = builder.MoveToImmutable();
        }
        var returnType = Required();
        var parameters = Types();
        return new MethodSignatureModel(returnType, parameters)
        {
            ReturnType = returnKind,
            ParameterTypes = parameterKinds,
        };
    }

    internal WasmFunctionImport Import() => new(String()!, String()!, FunctionType());

    internal WasmFunctionType FunctionType()
    {
        var count = Int();
        var parameters = ImmutableArray.CreateBuilder<CliValueKind>(count);
        for (var index = 0; index < count; index++) parameters.Add((CliValueKind)Byte());
        return new(parameters.MoveToImmutable(), (CliValueKind)Byte());
    }

    internal MethodInstanceModel Method()
    {
        var definition = methods.GetMethod(Entity());
        var declaring = Required();
        var arguments = Types();
        var signature = Signature();
        var createsOnly = Bool();
        var returned = Bool() ? ReturnedArguments() : null;
        var known = new KnownArgument[Int()];
        for (var index = 0; index < known.Length; index++)
        {
            known[index] = new(Int(), KnownValue());
        }
        return new MethodInstanceModel(definition, declaring, arguments, signature)
        {
            CreatesOnly = createsOnly,
            ReturnedArguments = returned,
            KnownArguments = known.Length == 0 ? null : KnownArgumentSet.Of(known),
        };
    }

    private ReturnedArgumentSet ReturnedArguments()
    {
        var arguments = new int[Int()];
        for (var index = 0; index < arguments.Length; index++) arguments[index] = Int();
        var values = Types();
        return new([.. arguments], values, Signature());
    }

    private KnownValue KnownValue() => (KnownValueKind)Byte() switch
    {
        KnownValueKind.Null => KnownNull.Instance,
        KnownValueKind.ExactObject => new KnownExactObject(Required()),
        KnownValueKind.Delegate => new KnownDelegateObject(Required(), Method()),
        KnownValueKind.Constant => new KnownInt32(Int()),
        KnownValueKind.TypeAnswers => new KnownTypeAnswers(TypeAnswers()),
        KnownValueKind.ObjectOrNull => new KnownObjectOrNull(Required()),
        var kind => throw new InvalidDataException($"Unknown known-value kind {kind} in a compiled unit."),
    };

    private KnownTypeAnswer[] TypeAnswers()
    {
        var answers = new KnownTypeAnswer[Int()];
        for (var index = 0; index < answers.Length; index++)
        {
            answers[index] = new(Required(), Byte() != 0);
        }
        return answers;
    }

    internal FieldInstanceModel Field()
    {
        var definition = fields.GetField(Entity());
        var declaring = Required();
        return new FieldInstanceModel(definition, declaring, Required());
    }
}
