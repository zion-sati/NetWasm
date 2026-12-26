// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Functions that report through errno, whose numbers and texts differ between C libraries: the managed side names an error
// by its place in this table, and asks for its number and its text.
#include <errno.h>
#include <string.h>

static const int errors[] = {
    E2BIG, EACCES, EADDRINUSE, EADDRNOTAVAIL, EADV, EAFNOSUPPORT, EAGAIN, EALREADY, EBADE, EBADF, EBADFD,
    EBADMSG, EBADR, EBADRQC, EBADSLT, EBFONT, EBUSY, ECANCELED, ECHILD, ECHRNG, ECOMM, ECONNABORTED,
    ECONNREFUSED, ECONNRESET, EDEADLK, EDESTADDRREQ, EDOM, EDOTDOT, EDQUOT, EEXIST, EFAULT, EFBIG, EHOSTDOWN,
    EHOSTUNREACH, EHWPOISON, EIDRM, EILSEQ, EINPROGRESS, EINTR, EINVAL, EIO, EISCONN, EISDIR, EISNAM,
    EKEYEXPIRED, EKEYREJECTED, EKEYREVOKED, EL2HLT, EL2NSYNC, EL3HLT, EL3RST, ELIBACC, ELIBBAD, ELIBEXEC,
    ELIBMAX, ELIBSCN, ELNRNG, ELOOP, EMEDIUMTYPE, EMFILE, EMLINK, EMSGSIZE, EMULTIHOP, ENAMETOOLONG, ENAVAIL,
    ENETDOWN, ENETRESET, ENETUNREACH, ENFILE, ENOANO, ENOBUFS, ENOCSI, ENODATA, ENODEV, ENOENT, ENOEXEC, ENOKEY,
    ENOLCK, ENOLINK, ENOMEDIUM, ENOMEM, ENOMSG, ENONET, ENOPKG, ENOPROTOOPT, ENOSPC, ENOSR, ENOSTR, ENOSYS,
    ENOTBLK, ENOTCONN, ENOTDIR, ENOTEMPTY, ENOTNAM, ENOTRECOVERABLE, ENOTSOCK, ENOTSUP, ENOTTY, ENOTUNIQ, ENXIO,
    EOVERFLOW, EOWNERDEAD, EPERM, EPFNOSUPPORT, EPIPE, EPROTO, EPROTONOSUPPORT, EPROTOTYPE, ERANGE, EREMCHG,
    EREMOTE, EREMOTEIO, ERESTART, ERFKILL, EROFS, ESHUTDOWN, ESOCKTNOSUPPORT, ESPIPE, ESRCH, ESRMNT, ESTALE,
    ESTRPIPE, ETIME, ETIMEDOUT, ETOOMANYREFS, ETXTBSY, EUCLEAN, EUNATCH, EUSERS, EXDEV, EXFULL,
};

static int errno_index(void)
{
    for (int index = 0; index < (int)(sizeof(errors) / sizeof(errors[0])); index++)
        if (errors[index] == errno)
            return index;
    return errno == 0 ? -1 : -2;
}

// Each returns, or adds, the place of the errno it was entered with: -1 for zero.
int mule_error_count(void) { return (int)(sizeof(errors) / sizeof(errors[0])); }

int mule_error_number(int index) { return errors[index]; }

const char *mule_error_text(int number) { return strerror(number); }

int mule_fail(int index)
{
    int entered = errno_index();
    errno = errors[index];
    return entered;
}

int mule_fail_raw(int value)
{
    int entered = errno_index();
    errno = value;
    return entered;
}

int mule_succeed(void) { return errno_index(); }

int mule_fail_array(int *values, int count, int index)
{
    int sum = errno_index();
    for (int i = 0; i < count; i++)
        sum += values[i];
    errno = errors[index];
    return sum;
}

int mule_fail_text(const char *text, int index)
{
    int length = 0;
    while (text[length] != 0)
        length++;
    errno = errors[index];
    return length;
}

double mule_fail_double(double value, int index)
{
    errno = errors[index];
    return value * 2;
}

struct mule_error_triple { int first; double second; int third; };

struct mule_error_triple mule_fail_struct(struct mule_error_triple value, int index)
{
    struct mule_error_triple result = { value.third, value.second, value.first };
    errno = errors[index];
    return result;
}
