// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/TypeAccessException.cs

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace System
{
    // TypeAccessException derives from TypeLoadException rather than MemberAccessException because in
    // pre-v4 releases of the runtime TypeLoadException was used in lieu of a TypeAccessException.
    [Serializable]
    [TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public class TypeAccessException : TypeLoadException
    {
        public TypeAccessException()
            : base(SR.Arg_TypeAccessException)
        {
            HResult = HResults.COR_E_TYPEACCESS;
        }

        public TypeAccessException(string? message)
            : base(message ?? SR.Arg_TypeAccessException)
        {
            HResult = HResults.COR_E_TYPEACCESS;
        }

        public TypeAccessException(string? message, Exception? inner)
            : base(message ?? SR.Arg_TypeAccessException, inner)
        {
            HResult = HResults.COR_E_TYPEACCESS;
        }

        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        [EditorBrowsable(EditorBrowsableState.Never)]
#if NETWASM
        // NetWasm: formatter deserialization is not supported; each exception type's constructor names its type.
        protected TypeAccessException(SerializationInfo info, StreamingContext context) =>
            throw new PlatformNotSupportedException("TypeAccessException formatter deserialization is not available on this NetWasm platform.");
#else
        protected TypeAccessException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
#endif
    }
}
