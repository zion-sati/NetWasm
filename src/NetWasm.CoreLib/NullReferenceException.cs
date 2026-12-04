// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/NullReferenceException.cs

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace System
{
    /// <summary>
    /// The exception that is thrown when there is an attempt to dereference a <see langword="null"/> object reference.
    /// </summary>
    [Serializable]
    [TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public class NullReferenceException : SystemException
    {
        public NullReferenceException()
            : base(SR.Arg_NullReferenceException)
        {
            HResult = HResults.E_POINTER;
        }

        public NullReferenceException(string? message)
            : base(message ?? SR.Arg_NullReferenceException)
        {
            HResult = HResults.E_POINTER;
        }

        public NullReferenceException(string? message, Exception? innerException)
            : base(message ?? SR.Arg_NullReferenceException, innerException)
        {
            HResult = HResults.E_POINTER;
        }

        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        [EditorBrowsable(EditorBrowsableState.Never)]
#if NETWASM
        // NetWasm: formatter deserialization is not supported; each exception type's constructor names its type.
        protected NullReferenceException(SerializationInfo info, StreamingContext context) =>
            throw new PlatformNotSupportedException("NullReferenceException formatter deserialization is not available on this NetWasm platform.");
#else
        protected NullReferenceException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
#endif
    }
}
