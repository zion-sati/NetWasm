// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#ifndef NETWASM_RUNTIME_ENVIRONMENT_PUBLISHER_H
#define NETWASM_RUNTIME_ENVIRONMENT_PUBLISHER_H

/* Reads the host's environment into libc's environ. */
void runtime_publish_environment(void);

#endif
