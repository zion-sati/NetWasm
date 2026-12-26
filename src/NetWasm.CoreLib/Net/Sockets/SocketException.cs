// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// NetWasm has no native socket errno mapping yet. Explicit SocketError values
// are preserved; messages describe that managed value without a host lookup.
using System.ComponentModel;
using System.Runtime.Serialization;

namespace System.Net.Sockets;

[Serializable]
[System.Runtime.CompilerServices.TypeForwardedFrom("System, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
public class SocketException : Win32Exception
{
    private readonly SocketError _errorCode;

    public SocketException() : base(0, null) => throw new PlatformNotSupportedException("SocketException host last-error lookup is not available on this NetWasm platform.");
    public SocketException(int errorCode) : this((SocketError)errorCode) { }
    public SocketException(int errorCode, string? message) : this((SocketError)errorCode, message) { }
    internal SocketException(SocketError errorCode) : this(errorCode, $"Socket error: {errorCode}.") { }
    internal SocketException(SocketError errorCode, string? message) : base((int)errorCode, message) { _errorCode = errorCode; }
    protected SocketException(SerializationInfo serializationInfo, StreamingContext streamingContext) : base(serializationInfo, streamingContext) { }
    public override string Message => base.Message;
    public SocketError SocketErrorCode => _errorCode;
    public override int ErrorCode => NativeErrorCode;
}
