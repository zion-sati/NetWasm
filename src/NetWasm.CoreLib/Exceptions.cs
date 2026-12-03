// Adapted from dotnet/runtime System.Private.CoreLib exception implementations.
// AggregateException support and dictionary-enumerator wiring are based on
// dotnet/runtime commit deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// The upstream implementation is licensed under MIT.
// Copyright (c) .NET Foundation and Contributors.
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace System
{
    [Serializable]
    [System.Runtime.CompilerServices.TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public partial class Exception : ISerializable
    {
        // Upstream's: derived exceptions set it (TypeLoadException's message, ArgumentException's).
        internal string? _message;
        private readonly Exception? _innerException;
        private string? _source;
        private string? _helpLink;
        private string? _stackTrace = null;
        private int _hResult;
        private Collections.IDictionary? _data;

        // Upstream's: what precedes an inner exception in ToString (AggregateException's too).
        private protected const string InnerExceptionPrefix = " ---> ";

        public Exception() => HResult = HResults.COR_E_EXCEPTION;
        public Exception(string? message)
        {
            _message = message;
            HResult = HResults.COR_E_EXCEPTION;
        }
        public Exception(string? message, Exception? innerException)
        {
            _message = message;
            _innerException = innerException;
            HResult = HResults.COR_E_EXCEPTION;
        }

        // Formatter execution is unavailable; retain the standard base contract
        // so derived library exception declarations and overrides bind normally.
        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        protected Exception(SerializationInfo info, StreamingContext context) =>
            throw new PlatformNotSupportedException("Exception formatter deserialization is not available on this NetWasm platform.");

        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        public virtual void GetObjectData(SerializationInfo info, StreamingContext context) =>
            throw new PlatformNotSupportedException("Exception.GetObjectData formatter serialization is not available on this NetWasm platform.");

        [Obsolete(Obsoletions.LegacyFormatterMessage, DiagnosticId = Obsoletions.LegacyFormatterDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        protected event EventHandler<SafeSerializationEventArgs> SerializeObjectState
        {
            add => throw new PlatformNotSupportedException("Exception.SerializeObjectState is not available on this NetWasm platform.");
            remove => throw new PlatformNotSupportedException("Exception.SerializeObjectState is not available on this NetWasm platform.");
        }

        public virtual string Message
        {
            get => _message ?? "An exception was thrown.";
        }
        public Exception? InnerException
        {
            get => _innerException;
        }
        public new Type GetType() => base.GetType();
        public virtual string? StackTrace => _stackTrace;
        // The frames the runtime captured at the throw, which StackTrace(Exception) reads without
        // calling a derived type's StackTrace override, as upstream reads its stack data.
        internal string? CapturedStackTrace => _stackTrace;
        public virtual string? Source { get => _source; set => _source = value; }
        public virtual string? HelpLink { get => _helpLink; set => _helpLink = value; }
        public int HResult { get => _hResult; set => _hResult = value; }
        public virtual Collections.IDictionary Data
        {
            get => _data ??= new Collections.ListDictionaryInternal();
        }

        public virtual Exception GetBaseException()
        {
            var current = this;
            while (current.InnerException is not null)
            {
                current = current.InnerException;
            }
            return current;
        }

        // Upstream's shape: the class name, the message after ": ", the inner exception after " ---> " and the end
        // of its stack trace, then this exception's stack trace. NetWasm: the class name is the type's name, or its
        // ID without names (issue 225).
        public override string ToString()
        {
            string className = GetType().ToString();
            string message = Message;
            string result = string.IsNullOrEmpty(message) ? className : className + ": " + message;
            if (_innerException is not null)
            {
                result += Environment.NewLine + InnerExceptionPrefix + _innerException.ToString() + Environment.NewLine +
                    "   --- End of inner exception stack trace ---";
            }
            string? stackTrace = StackTrace;
            if (stackTrace is not null)
            {
                result += Environment.NewLine + stackTrace;
            }
            return result;
        }
    }

}

namespace System
{
    [Serializable]
    [System.Runtime.CompilerServices.TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public class ContextMarshalException : SystemException
    {
        // Retain the standard constructor for derived-library compatibility.
        [System.Obsolete(System.Obsoletions.LegacyFormatterImplMessage, DiagnosticId = System.Obsoletions.LegacyFormatterImplDiagId, UrlFormat = System.Obsoletions.SharedUrlFormat)]
        protected ContextMarshalException(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context) =>
            throw new System.PlatformNotSupportedException("ContextMarshalException formatter deserialization is not available on this NetWasm platform.");
        public ContextMarshalException() => HResult = HResults.COR_E_CONTEXTMARSHAL; public ContextMarshalException(string? message) : base(message) => HResult = HResults.COR_E_CONTEXTMARSHAL; public ContextMarshalException(string? message, Exception? innerException) : base(message, innerException) => HResult = HResults.COR_E_CONTEXTMARSHAL;
    }
}

namespace System.Diagnostics
{
}

namespace System.Runtime
{
}

namespace System.Runtime.CompilerServices
{
}

namespace System.Runtime.InteropServices
{
}

namespace System.Security.Cryptography
{
}

namespace System.Security
{
}

namespace System.Runtime.ExceptionServices
{
    public sealed class ExceptionDispatchInfo
    {
        private readonly System.Exception _sourceException;
        private ExceptionDispatchInfo(System.Exception sourceException) => _sourceException = sourceException;
        public System.Exception SourceException
        {
            get => _sourceException;
        }
        // NetWasm records a stack trace when an exception is thrown; one created and returned unthrown
        // keeps none, as upstream's would before it is thrown.
        public static System.Exception SetCurrentStackTrace(System.Exception source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return source;
        }

        public static ExceptionDispatchInfo Capture(System.Exception sourceException) =>
            sourceException is null ? throw new System.ArgumentNullException(nameof(sourceException)) : new(sourceException);
        // As upstream's, neither returns.
        [System.Diagnostics.CodeAnalysis.DoesNotReturn]
        public void Throw() => InternalThrow(_sourceException);
        [System.Diagnostics.CodeAnalysis.DoesNotReturn]
        public static void Throw(System.Exception sourceException) =>
            InternalThrow(sourceException ?? throw new System.ArgumentNullException(
                nameof(sourceException)));

        [System.Diagnostics.CodeAnalysis.DoesNotReturn]
        [System.Runtime.CompilerServices.MethodImpl(
            System.Runtime.CompilerServices.MethodImplOptions.InternalCall)]
        private static extern void InternalThrow(System.Exception sourceException);
    }
}

namespace System.Collections.Generic
{
}
