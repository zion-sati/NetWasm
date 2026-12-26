// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Types;

public sealed class TypeDefinitionReaderTests
{
    [Fact]
    public void ATypesModelIsWhatItsDefinitionSays()
    {
        using var assembly = CompiledAssembly.Of("""
            using System.Runtime.InteropServices;
            namespace Fixture
            {
                public interface IVariant<out TOut, in TIn, T> where T : class, new() { }
                public abstract class Abstract { static Abstract() { } public class Nested { } }
                public sealed class Sealed { public static int Value = 1; }
                [StructLayout(LayoutKind.Explicit, Size = 24, Pack = 2)] public struct Explicit { [FieldOffset(8)] public int A; }
                public ref struct Span { }
                [System.Runtime.CompilerServices.InlineArray(5)] public struct Buffer { private int _first; }
                [System.Flags] public enum Flags : byte { One = 1, Two = 2 }
                public enum Plain { Zero }
                public struct ValueType { }
                public struct Enum { }
                public delegate void Handler();
            }
            """);
        var types = assembly.Definitions().Types.Values.ToDictionary(type => type.Name);

        var variant = types["IVariant`3"];
        Assert.Equal((true, true, 3), (variant.IsInterface, variant.IsAbstract, variant.GenericArity));
        Assert.Equal(["TOut", "TIn", "T"], variant.GenericParameterNames);
        Assert.Equal([CliGenericVariance.Covariant, CliGenericVariance.Contravariant, CliGenericVariance.Invariant], variant.GenericParameterVariances);
        Assert.Equal((int)(GenericParameterAttributes.ReferenceTypeConstraint | GenericParameterAttributes.DefaultConstructorConstraint),
            variant.GenericParameterAttributes[2]);
        Assert.Equal(("Fixture", true, false, false, CliTypeLayoutKind.Auto), (types["Abstract"].Namespace, types["Abstract"].IsAbstract,
            types["Abstract"].IsSealed, types["Abstract"].IsBeforeFieldInit, types["Abstract"].LayoutKind));
        Assert.Equal((types["Abstract"].Key, null), (types["Abstract+Nested"].DeclaringType, types["Abstract"].DeclaringType));
        Assert.Equal((true, true, false), (types["Sealed"].IsSealed, types["Sealed"].IsBeforeFieldInit, types["Sealed"].IsValueType));
        Assert.Equal((CliTypeLayoutKind.Explicit, 2, 24, true), (types["Explicit"].LayoutKind, types["Explicit"].PackingSize,
            types["Explicit"].DeclaredSize, types["Explicit"].IsValueType));
        Assert.Equal((true, CliTypeLayoutKind.Sequential, 5, 0), (types["Span"].IsByRefLike, types["Span"].LayoutKind,
            types["Buffer"].InlineArrayLength, types["Span"].InlineArrayLength));
        Assert.Equal((true, true, "primitive:u1", true), (types["Flags"].IsEnum, types["Flags"].IsFlagsEnum,
            types["Flags"].EnumUnderlyingType.CanonicalName, types["Flags"].IsValueType));
        Assert.Equal([new EnumMemberModel("One", 1), new EnumMemberModel("Two", 2)], types["Flags"].EnumMembers);
        Assert.Equal((true, false), (types["Plain"].IsEnum, types["Plain"].IsFlagsEnum));
        // The core library's own two are no value types.
        Assert.False(types["ValueType"].IsValueType || types["Enum"].IsValueType);
        Assert.Empty(types["Sealed"].EnumMembers);
        Assert.Equal(["Handler"], types.Values.Where(type => type.IsDelegate).Select(type => type.Name));
    }
}
