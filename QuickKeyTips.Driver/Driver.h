#pragma once

#include <ntifs.h>
#include "Shared/QuickKeyTipsDriverProtocol.h"

#define QKT_POOL_TAG 'tKQQ'
#define QKT_DEVICE_NAME L"\\Device\\QuickKeyTipsDrv"
#define QKT_SYMBOLIC_LINK_NAME L"\\DosDevices\\QuickKeyTipsDrv"

DRIVER_INITIALIZE DriverEntry;

_IRQL_requires_max_(PASSIVE_LEVEL)
NTSTATUS QktEnumerateHotkeys(
    _Out_writes_bytes_(OutputLength) PVOID OutputBuffer,
    _In_ ULONG OutputLength,
    _Out_ PULONG_PTR Information);
