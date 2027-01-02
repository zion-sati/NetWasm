// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Buffers.Binary;

namespace System.Net.Sockets
{
    // An option given or asked for as bytes. Upstream hands the caller's buffer to setsockopt and getsockopt, so the bytes are
    // what Linux has there: an int, or for a timeout and for Linger a structure. A program that uses no such overload has none
    // of this.
    internal static class SocketOptionBytes
    {
        // A timeval: seconds and microseconds, 64 bits each.
        private const int TimeoutSize = 16;
        private const int LingerSize = 8;

        internal static bool IsStructure(SocketOptionLevel level, SocketOptionName name) =>
            level == SocketOptionLevel.Socket &&
            name is SocketOptionName.ReceiveTimeout or SocketOptionName.SendTimeout or SocketOptionName.Linger;

        internal static unsafe Interop.Error Set(SafeSocketHandle handle, SocketOptionLevel level, SocketOptionName name, ReadOnlySpan<byte> value)
        {
            if (value.IsEmpty)
            {
                return Interop.Error.EFAULT;
            }
            if (IsStructure(level, name))
            {
                return name == SocketOptionName.Linger ? SetLinger(handle, value) : SetTimeout(handle, name, value);
            }
            // IP's options are the ones that Linux takes from a single byte.
            var single = level == SocketOptionLevel.IP && value.Length < sizeof(int);
            if (!single && (value.Length < sizeof(int) || (IsExact(level, name) && value.Length != sizeof(int))))
            {
                return Interop.Error.EINVAL;
            }
            var number = single ? value[0] : BinaryPrimitives.ReadInt32LittleEndian(value);
            return Interop.Sys.SetSockOpt(handle, level, name, (byte*)&number, sizeof(int));
        }

        // Writes as much of the structure as the buffer holds, and returns its length.
        internal static unsafe Interop.Error Get(SafeSocketHandle handle, SocketOptionName name, Span<byte> destination, out int length)
        {
            Span<byte> value = stackalloc byte[TimeoutSize];
            if (name == SocketOptionName.Linger)
            {
                Interop.Sys.LingerOption option;
                var error = Interop.Sys.GetLingerOption(handle, &option);
                if (error != Interop.Error.SUCCESS)
                {
                    length = 0;
                    return error;
                }
                BinaryPrimitives.WriteInt32LittleEndian(value, option.OnOff);
                BinaryPrimitives.WriteInt32LittleEndian(value[sizeof(int)..], option.Seconds);
                value = value[..LingerSize];
            }
            else
            {
                var milliseconds = Math.Max(name == SocketOptionName.ReceiveTimeout ? handle.ReceiveTimeout : handle.SendTimeout, 0);
                BinaryPrimitives.WriteInt64LittleEndian(value, milliseconds / 1000);
                BinaryPrimitives.WriteInt64LittleEndian(value[sizeof(long)..], milliseconds % 1000 * 1000);
            }
            length = Math.Min(value.Length, destination.Length);
            value[..length].CopyTo(destination);
            return Interop.Error.SUCCESS;
        }

        // System.Native takes exactly an int for these two.
        private static bool IsExact(SocketOptionLevel level, SocketOptionName name) =>
            level == SocketOptionLevel.Socket && name is SocketOptionName.ReuseAddress or SocketOptionName.ExclusiveAddressUse;

        private static unsafe Interop.Error SetLinger(SafeSocketHandle handle, ReadOnlySpan<byte> value)
        {
            if (value.Length < LingerSize)
            {
                return Interop.Error.EINVAL;
            }
            var enabled = BinaryPrimitives.ReadInt32LittleEndian(value);
            // As Socket does with a LingerOption: WASI's sockets have no way to wait for their data at the close.
            if (enabled != 0) throw new PlatformNotSupportedException();
            var option = new Interop.Sys.LingerOption
            {
                OnOff = enabled,
                Seconds = BinaryPrimitives.ReadInt32LittleEndian(value[sizeof(int)..]),
            };
            return Interop.Sys.SetLingerOption(handle, &option);
        }

        // A part of a millisecond counts as a whole one. Zero is no timeout, and so is one too long to count in milliseconds;
        // one below zero has passed already, so it is the shortest.
        private static Interop.Error SetTimeout(SafeSocketHandle handle, SocketOptionName name, ReadOnlySpan<byte> value)
        {
            if (value.Length < TimeoutSize)
            {
                return Interop.Error.EINVAL;
            }
            var seconds = BinaryPrimitives.ReadInt64LittleEndian(value);
            var microseconds = BinaryPrimitives.ReadInt64LittleEndian(value[sizeof(long)..]);
            if (microseconds is < 0 or >= 1_000_000)
            {
                return Interop.Error.EDOM;
            }
            var milliseconds = seconds switch
            {
                < 0 => 1,
                >= int.MaxValue / 1000 => 0,
                _ => (int)(seconds * 1000 + (microseconds + 999) / 1000),
            };
            // As in Socket.PrepareTimeout.
            if (milliseconds > 0 && !System.Runtime.InteropServices.Network.WasiNetworkTimeouts.TryEnable())
            {
                return Interop.Error.EOPNOTSUPP;
            }
            var timeout = milliseconds == 0 ? -1 : milliseconds;
            if (name == SocketOptionName.ReceiveTimeout) handle.ReceiveTimeout = timeout;
            else handle.SendTimeout = timeout;
            return Interop.Error.SUCCESS;
        }
    }
}
