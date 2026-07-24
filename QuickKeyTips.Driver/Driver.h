#pragma once

#include <ntifs.h>
#include "Shared/QuickKeyTipsDriverProtocol.h"

#define QKT_POOL_TAG 'tKQQ'
#define QKT_DEVICE_NAME L"\\Device\\QuickKeyTipsDrv"
#define QKT_SYMBOLIC_LINK_NAME L"\\DosDevices\\QuickKeyTipsDrv"

DRIVER_INITIALIZE DriverEntry;

_IRQL_requires_max_(PASSIVE_LEVEL)
NTSTATUS QktEnumerateHotkeys(
    _Inout_updates_bytes_(OutputLength) PVOID SystemBuffer,
    _In_ ULONG InputLength,
    _In_ ULONG OutputLength,
    _In_ BOOLEAN OpenArkCompatible,
    _Out_ PULONG_PTR Information);
