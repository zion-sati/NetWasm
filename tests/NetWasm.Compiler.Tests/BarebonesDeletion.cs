// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

#pragma warning disable CA1822 // The arena's methods are called on one.

using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Stands for NetWasm.Memory where a shared program runs on desktop, whose garbage collector frees what the program deletes.
internal static class Memory
{
    public static void Delete(object? value) => _ = value;
}

// An arena on .NET, whose collector frees what it hands out.
internal sealed class Arena : IDisposable
{
    public Arena() { }

    public Arena(Span<byte> memory) => _ = memory;

    public Span<T> Span<T>(int count) => new T[count];

    public string String(string value) => value;

    public string String(ReadOnlySpan<char> value) => new(value);

    public string String(int length, out Span<char> characters)
    {
        var text = new string('\0', length);
        characters = MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(text.AsSpan()), length);
        return text;
    }

    public T Own<T>(T value) where T : class => value;

    public void Reset() { }

    public void Dispose() { }
}
