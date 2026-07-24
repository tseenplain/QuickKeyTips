#include "Driver.h"
#include <ntimage.h>
#include <ntstrsafe.h>
#include <wdmsec.h>
#include <initguid.h>

DEFINE_GUID(
    GUID_DEVCLASS_QUICK_KEY_TIPS,
    0x2b6309f7,
    0x7888,
    0x47f4,
    0x9a,
    0x6d,
    0x56,
    0xdb,
    0x22,
    0xe8,
    0x94,
    0x92);

typedef enum _SYSTEM_INFORMATION_CLASS_PRIVATE
{
    QktSystemModuleInformation = 0x0B
} SYSTEM_INFORMATION_CLASS_PRIVATE;

typedef struct _QKT_SYSTEM_MODULE_ENTRY
{
    HANDLE Section;
    PVOID MappedBase;
    PVOID ImageBase;
    ULONG ImageSize;
    ULONG Flags;
    USHORT LoadOrderIndex;
    USHORT InitOrderIndex;
    USHORT LoadCount;
    USHORT OffsetToFileName;
    UCHAR FullPathName[256];
} QKT_SYSTEM_MODULE_ENTRY, *PQKT_SYSTEM_MODULE_ENTRY;

typedef struct _QKT_SYSTEM_MODULES
{
    ULONG NumberOfModules;
    QKT_SYSTEM_MODULE_ENTRY Modules[1];
} QKT_SYSTEM_MODULES, *PQKT_SYSTEM_MODULES;

typedef struct _QKT_INTERNAL_HOTKEY
{
    PVOID ThreadInfo;
    PVOID Callback;
    PVOID WindowInfo;
    USHORT Modifiers;
    USHORT AdditionalModifiers;
    ULONG VirtualKey;
    ULONG Identifier;
    ULONG Padding;
    PVOID Next;
} QKT_INTERNAL_HOTKEY, *PQKT_INTERNAL_HOTKEY;

typedef struct _QKT_INTERNAL_HOTKEY_WIN11
{
    PVOID ThreadInfo;
    PVOID Callback;
    PVOID WindowInfo;
    PVOID Reserved;
    USHORT Modifiers;
    USHORT AdditionalModifiers;
    ULONG VirtualKey;
    ULONG Identifier;
    ULONG Padding;
    PVOID Next;
} QKT_INTERNAL_HOTKEY_WIN11, *PQKT_INTERNAL_HOTKEY_WIN11;

typedef struct _QKT_INTERNAL_THREAD_INFO
{
    PETHREAD Thread;
} QKT_INTERNAL_THREAD_INFO, *PQKT_INTERNAL_THREAD_INFO;

typedef struct _QKT_INTERNAL_WINDOW_INFO
{
    ULONG_PTR WindowHandle;
} QKT_INTERNAL_WINDOW_INFO, *PQKT_INTERNAL_WINDOW_INFO;

C_ASSERT(sizeof(QKT_HOTKEY_RESPONSE_HEADER) == 24);
C_ASSERT(sizeof(QKT_HOTKEY_ITEM) == 92);
C_ASSERT(sizeof(QKT_HOTKEY_REQUEST) == 32);
C_ASSERT(FIELD_OFFSET(QKT_INTERNAL_HOTKEY, Next) == 40);
C_ASSERT(sizeof(QKT_INTERNAL_HOTKEY) == 48);
C_ASSERT(FIELD_OFFSET(QKT_INTERNAL_HOTKEY_WIN11, Modifiers) == 32);
C_ASSERT(FIELD_OFFSET(QKT_INTERNAL_HOTKEY_WIN11, VirtualKey) == 36);
C_ASSERT(FIELD_OFFSET(QKT_INTERNAL_HOTKEY_WIN11, Identifier) == 40);
C_ASSERT(FIELD_OFFSET(QKT_INTERNAL_HOTKEY_WIN11, Next) == 48);
C_ASSERT(sizeof(QKT_INTERNAL_HOTKEY_WIN11) == 56);

#define QKT_NODE_LAYOUT_WIN11 MAXULONG

NTSYSAPI NTSTATUS NTAPI ZwQuerySystemInformation(
    _In_ SYSTEM_INFORMATION_CLASS_PRIVATE SystemInformationClass,
    _Out_writes_bytes_opt_(SystemInformationLength) PVOID SystemInformation,
    _In_ ULONG SystemInformationLength,
    _Out_opt_ PULONG ReturnLength);

NTSYSAPI PVOID NTAPI RtlFindExportedRoutineByName(
    _In_ PVOID ImageBase,
    _In_ PCCH RoutineName);

NTKERNELAPI PCHAR PsGetProcessImageFileName(_In_ PEPROCESS Process);

typedef PVOID(NTAPI* QKT_GET_USER_SESSION_STATE)(VOID);

static PDEVICE_OBJECT QktDeviceObject;
static UNICODE_STRING QktSymbolicLink;

static BOOLEAN QktIsKernelPointer(_In_opt_ PVOID Address)
{
    return Address != NULL &&
        (ULONG_PTR)Address >= (ULONG_PTR)MmSystemRangeStart &&
        (((ULONG_PTR)Address & (sizeof(PVOID) - 1)) == 0);
}

static NTSTATUS QktCopyVirtual(
    _In_ PVOID Source,
    _Out_writes_bytes_(Size) PVOID Destination,
    _In_ SIZE_T Size)
{
    MM_COPY_ADDRESS sourceAddress;
    SIZE_T copied = 0;

    if (!QktIsKernelPointer(Source) || Destination == NULL || Size == 0)
    {
        return STATUS_INVALID_ADDRESS;
    }

    sourceAddress.VirtualAddress = Source;
    NTSTATUS status = MmCopyMemory(
        Destination,
        sourceAddress,
        Size,
        MM_COPY_MEMORY_VIRTUAL,
        &copied);
    return NT_SUCCESS(status) && copied == Size ? STATUS_SUCCESS : STATUS_PARTIAL_COPY;
}

static BOOLEAN QktAsciiEndsWithInsensitive(
    _In_reads_bytes_(TextLength) const UCHAR* Text,
    _In_ ULONG TextLength,
    _In_z_ const CHAR* Suffix)
{
    SIZE_T suffixLength = strlen(Suffix);
    if (suffixLength > TextLength)
    {
        return FALSE;
    }

    ULONG start = TextLength - (ULONG)suffixLength;
    for (ULONG index = 0; index < suffixLength; index++)
    {
        CHAR left = (CHAR)Text[start + index];
        CHAR right = Suffix[index];
        if (left >= 'A' && left <= 'Z')
        {
            left = (CHAR)(left - 'A' + 'a');
        }

        if (right >= 'A' && right <= 'Z')
        {
            right = (CHAR)(right - 'A' + 'a');
        }

        if (left != right)
        {
            return FALSE;
        }
    }

    return TRUE;
}

static NTSTATUS QktFindSystemModule(
    _In_z_ const CHAR* ModuleName,
    _Out_ PVOID* ImageBase,
    _Out_ PULONG ImageSize)
{
    *ImageBase = NULL;
    *ImageSize = 0;

    ULONG required = 0;
    NTSTATUS status = ZwQuerySystemInformation(
        QktSystemModuleInformation,
        NULL,
        0,
        &required);
    if (required == 0 || (status != STATUS_INFO_LENGTH_MISMATCH && !NT_SUCCESS(status)))
    {
        return NT_SUCCESS(status) ? STATUS_NOT_FOUND : status;
    }

    PQKT_SYSTEM_MODULES modules = (PQKT_SYSTEM_MODULES)ExAllocatePoolWithTag(
        NonPagedPoolNx,
        required,
        QKT_POOL_TAG);
    if (modules == NULL)
    {
        return STATUS_INSUFFICIENT_RESOURCES;
    }

    RtlZeroMemory(modules, required);
    status = ZwQuerySystemInformation(
        QktSystemModuleInformation,
        modules,
        required,
        &required);
    if (!NT_SUCCESS(status))
    {
        ExFreePoolWithTag(modules, QKT_POOL_TAG);
        return status;
    }

    for (ULONG index = 0; index < modules->NumberOfModules; index++)
    {
        PQKT_SYSTEM_MODULE_ENTRY module = &modules->Modules[index];
        ULONG pathLength = 0;
        while (pathLength < RTL_NUMBER_OF(module->FullPathName) &&
            module->FullPathName[pathLength] != 0)
        {
            pathLength++;
        }

        if (QktAsciiEndsWithInsensitive(module->FullPathName, pathLength, ModuleName))
        {
            *ImageBase = module->ImageBase;
            *ImageSize = module->ImageSize;
            ExFreePoolWithTag(modules, QKT_POOL_TAG);
            return STATUS_SUCCESS;
        }
    }

    ExFreePoolWithTag(modules, QKT_POOL_TAG);
    return STATUS_NOT_FOUND;
}

static NTSTATUS QktFindWin32kModule(
    _Out_ PVOID* ImageBase,
    _Out_ PULONG ImageSize)
{
    NTSTATUS status = QktFindSystemModule("win32kfull.sys", ImageBase, ImageSize);
    return NT_SUCCESS(status)
        ? status
        : QktFindSystemModule("win32k.sys", ImageBase, ImageSize);
}

static NTSTATUS QktFindDataSection(
    _In_ PVOID ImageBase,
    _In_ ULONG ImageSize,
    _Out_ PVOID* SectionBase,
    _Out_ PULONG SectionSize)
{
    IMAGE_DOS_HEADER dosHeader;
    NTSTATUS status = QktCopyVirtual(ImageBase, &dosHeader, sizeof(dosHeader));
    if (!NT_SUCCESS(status) || dosHeader.e_magic != IMAGE_DOS_SIGNATURE ||
        dosHeader.e_lfanew <= 0 || (ULONG)dosHeader.e_lfanew >= ImageSize)
    {
        return STATUS_INVALID_IMAGE_FORMAT;
    }

    PVOID ntAddress = (PUCHAR)ImageBase + dosHeader.e_lfanew;
    IMAGE_NT_HEADERS64 ntHeaders;
    status = QktCopyVirtual(ntAddress, &ntHeaders, sizeof(ntHeaders));
    if (!NT_SUCCESS(status) || ntHeaders.Signature != IMAGE_NT_SIGNATURE ||
        ntHeaders.OptionalHeader.Magic != IMAGE_NT_OPTIONAL_HDR64_MAGIC ||
        ntHeaders.FileHeader.NumberOfSections == 0 ||
        ntHeaders.FileHeader.NumberOfSections > 96)
    {
        return STATUS_INVALID_IMAGE_FORMAT;
    }

    PVOID sectionAddress = (PUCHAR)ntAddress +
        FIELD_OFFSET(IMAGE_NT_HEADERS64, OptionalHeader) +
        ntHeaders.FileHeader.SizeOfOptionalHeader;
    for (USHORT index = 0; index < ntHeaders.FileHeader.NumberOfSections; index++)
    {
        IMAGE_SECTION_HEADER section;
        status = QktCopyVirtual(
            (PUCHAR)sectionAddress + (index * sizeof(section)),
            &section,
            sizeof(section));
        if (!NT_SUCCESS(status))
        {
            return status;
        }

        if (RtlCompareMemory(section.Name, ".data", 5) == 5 && section.Name[5] == 0)
        {
            ULONG size = section.Misc.VirtualSize;
            if (size == 0 || size > (16 * 1024 * 1024) ||
                section.VirtualAddress >= ImageSize ||
                size > ImageSize - section.VirtualAddress)
            {
                return STATUS_INVALID_IMAGE_FORMAT;
            }

            *SectionBase = (PUCHAR)ImageBase + section.VirtualAddress;
            *SectionSize = size;
            return STATUS_SUCCESS;
        }
    }

    return STATUS_NOT_FOUND;
}

static NTSTATUS QktFindSessionHotkeyOffset(
    _In_ PVOID ImageBase,
    _In_ ULONG ImageSize,
    _Out_ PULONG HotkeyOffset)
{
    static const UCHAR firstPattern[] = { 0x48, 0x8B, 0x94, 0xD8 };
    static const UCHAR secondPattern[] = { 0x48, 0x89, 0x57, 0x30 };

    IMAGE_DOS_HEADER dosHeader;
    NTSTATUS status = QktCopyVirtual(ImageBase, &dosHeader, sizeof(dosHeader));
    if (!NT_SUCCESS(status) || dosHeader.e_magic != IMAGE_DOS_SIGNATURE ||
        dosHeader.e_lfanew <= 0 || (ULONG)dosHeader.e_lfanew >= ImageSize)
    {
        return STATUS_INVALID_IMAGE_FORMAT;
    }

    PVOID ntAddress = (PUCHAR)ImageBase + dosHeader.e_lfanew;
    IMAGE_NT_HEADERS64 ntHeaders;
    status = QktCopyVirtual(ntAddress, &ntHeaders, sizeof(ntHeaders));
    if (!NT_SUCCESS(status) || ntHeaders.Signature != IMAGE_NT_SIGNATURE ||
        ntHeaders.OptionalHeader.Magic != IMAGE_NT_OPTIONAL_HDR64_MAGIC ||
        ntHeaders.FileHeader.NumberOfSections == 0 ||
        ntHeaders.FileHeader.NumberOfSections > 96)
    {
        return STATUS_INVALID_IMAGE_FORMAT;
    }

    PVOID sectionAddress = (PUCHAR)ntAddress +
        FIELD_OFFSET(IMAGE_NT_HEADERS64, OptionalHeader) +
        ntHeaders.FileHeader.SizeOfOptionalHeader;
    ULONG matchCount = 0;
    ULONG matchedOffset = 0;
    for (USHORT sectionIndex = 0;
        sectionIndex < ntHeaders.FileHeader.NumberOfSections;
        sectionIndex++)
    {
        IMAGE_SECTION_HEADER section;
        status = QktCopyVirtual(
            (PUCHAR)sectionAddress + (sectionIndex * sizeof(section)),
            &section,
            sizeof(section));
        if (!NT_SUCCESS(status))
        {
            return status;
        }

        ULONG size = section.Misc.VirtualSize;
        if ((section.Characteristics & IMAGE_SCN_CNT_CODE) == 0 ||
            size < 12 || size > (16 * 1024 * 1024) ||
            section.VirtualAddress >= ImageSize ||
            size > ImageSize - section.VirtualAddress)
        {
            continue;
        }

        PUCHAR snapshot = (PUCHAR)ExAllocatePoolWithTag(
            NonPagedPoolNx,
            size,
            QKT_POOL_TAG);
        if (snapshot == NULL)
        {
            return STATUS_INSUFFICIENT_RESOURCES;
        }

        status = QktCopyVirtual(
            (PUCHAR)ImageBase + section.VirtualAddress,
            snapshot,
            size);
        if (!NT_SUCCESS(status))
        {
            ExFreePoolWithTag(snapshot, QKT_POOL_TAG);
            return status;
        }

        for (ULONG index = 0; index + 12 <= size; index++)
        {
            if (RtlCompareMemory(&snapshot[index], firstPattern, sizeof(firstPattern)) !=
                    sizeof(firstPattern) ||
                RtlCompareMemory(&snapshot[index + 8], secondPattern, sizeof(secondPattern)) !=
                    sizeof(secondPattern))
            {
                continue;
            }

            ULONG candidateOffset = 0;
            RtlCopyMemory(&candidateOffset, &snapshot[index + 4], sizeof(candidateOffset));
            if (candidateOffset == 0 || candidateOffset == MAXULONG ||
                candidateOffset > (16 * 1024 * 1024))
            {
                continue;
            }

            matchedOffset = candidateOffset;
            matchCount++;
        }

        ExFreePoolWithTag(snapshot, QKT_POOL_TAG);
    }

    if (matchCount != 1)
    {
        return matchCount == 0 ? STATUS_NOT_FOUND : STATUS_OBJECT_NAME_COLLISION;
    }

    *HotkeyOffset = matchedOffset;
    return STATUS_SUCCESS;
}

static BOOLEAN QktReadHotkeyNode(
    _In_ PVOID Address,
    _In_ ULONG NodeShift,
    _Out_ PQKT_INTERNAL_HOTKEY Node)
{
    if (!QktIsKernelPointer(Address))
    {
        return FALSE;
    }

    if (NodeShift == QKT_NODE_LAYOUT_WIN11)
    {
        QKT_INTERNAL_HOTKEY_WIN11 rawNode;
        if (!NT_SUCCESS(QktCopyVirtual(Address, &rawNode, sizeof(rawNode))))
        {
            return FALSE;
        }

        RtlZeroMemory(Node, sizeof(*Node));
        Node->ThreadInfo = rawNode.ThreadInfo;
        Node->Callback = rawNode.Callback;
        Node->WindowInfo = rawNode.WindowInfo;
        Node->Modifiers = rawNode.Modifiers;
        Node->AdditionalModifiers = rawNode.AdditionalModifiers;
        Node->VirtualKey = rawNode.VirtualKey;
        Node->Identifier = rawNode.Identifier;
        Node->Padding = rawNode.Padding;
        Node->Next = rawNode.Next;
        return Node->Next == NULL || QktIsKernelPointer(Node->Next);
    }

    if (NodeShift > 224 || (ULONG_PTR)Address > MAXULONG_PTR - NodeShift)
    {
        return FALSE;
    }

    if (!NT_SUCCESS(QktCopyVirtual((PUCHAR)Address + NodeShift, Node, sizeof(*Node))))
    {
        return FALSE;
    }

    return Node->Next == NULL || QktIsKernelPointer(Node->Next);
}

static BOOLEAN QktOpenArkReadPointer(
    _In_ PVOID* Address,
    _Out_ PVOID* Value)
{
    // 兼容 OpenArk 的实时数据节读取，同时用 SEH 隔离失效映射。
    if (Address == NULL || !MmIsAddressValid(Address))
    {
        return FALSE;
    }

    __try
    {
        *Value = *(volatile PVOID*)Address;
        return TRUE;
    }
    __except (EXCEPTION_EXECUTE_HANDLER)
    {
        return FALSE;
    }
}

static BOOLEAN QktOpenArkReadHotkeyNode(
    _In_ PVOID Address,
    _Out_ PQKT_INTERNAL_HOTKEY Node)
{
    if (Address == NULL || !MmIsAddressValid(Address))
    {
        return FALSE;
    }

    __try
    {
        RtlCopyMemory(Node, Address, sizeof(*Node));
        return TRUE;
    }
    __except (EXCEPTION_EXECUTE_HANDLER)
    {
        return FALSE;
    }
}

static BOOLEAN QktIsRegisteredSlot(
    _In_ const QKT_HOTKEY_REQUEST* Request,
    _In_ ULONG Slot)
{
    return (Request->RegisteredSlots[Slot >> 3] & (UCHAR)(1u << (Slot & 7))) != 0;
}

static ULONG QktCountRegisteredSlots(_In_ const QKT_HOTKEY_REQUEST* Request)
{
    ULONG count = 0;
    for (ULONG slot = 0; slot < QKT_PLACEHOLDER_MAX_VK; slot++)
    {
        if (QktIsRegisteredSlot(Request, slot))
        {
            count++;
        }
    }

    return count;
}

static ULONG QktVirtualKeyFromSlot(_In_ ULONG Slot)
{
    return Slot == 0 ? QKT_PLACEHOLDER_MAX_VK : Slot;
}

static BOOLEAN QktChainContainsPlaceholder(
    _In_opt_ PVOID FirstNode,
    _In_ ULONG Slot,
    _In_ const QKT_HOTKEY_REQUEST* Request,
    _In_ ULONG NodeShift)
{
    ULONG virtualKey = QktVirtualKeyFromSlot(Slot);
    ULONG expectedIdentifier = Request->PlaceholderIdentifierBase + virtualKey;
    PVOID current = FirstNode;
    for (ULONG visited = 0; current != NULL && visited < 256; visited++)
    {
        QKT_INTERNAL_HOTKEY node;
        if (!QktReadHotkeyNode(current, NodeShift, &node))
        {
            return FALSE;
        }

        if ((node.VirtualKey & 0x7F) == Slot && node.Identifier == expectedIdentifier)
        {
            return TRUE;
        }

        current = node.Next;
    }

    return FALSE;
}

static BOOLEAN QktValidateTable(
    _In_reads_(QKT_PLACEHOLDER_MAX_VK) PVOID* Table,
    _In_ const QKT_HOTKEY_REQUEST* Request,
    _In_ ULONG NodeShift)
{
    for (ULONG slot = 0; slot < QKT_PLACEHOLDER_MAX_VK; slot++)
    {
        if (!QktIsRegisteredSlot(Request, slot))
        {
            continue;
        }

        if (!QktIsKernelPointer(Table[slot]) ||
            !QktChainContainsPlaceholder(Table[slot], slot, Request, NodeShift))
        {
            return FALSE;
        }
    }

    return TRUE;
}

static BOOLEAN QktReadRawVirtualKey(
    _In_ PVOID NodeAddress,
    _In_ ULONG NodeShift,
    _Out_ PULONG VirtualKey)
{
    if (!QktIsKernelPointer(NodeAddress))
    {
        return FALSE;
    }

    PVOID virtualKeyAddress = NULL;
    if (NodeShift == QKT_NODE_LAYOUT_WIN11)
    {
        virtualKeyAddress = (PUCHAR)NodeAddress +
            FIELD_OFFSET(QKT_INTERNAL_HOTKEY_WIN11, VirtualKey);
    }
    else
    {
        if (NodeShift > 224 || (ULONG_PTR)NodeAddress > MAXULONG_PTR - NodeShift)
        {
            return FALSE;
        }

        virtualKeyAddress = (PUCHAR)NodeAddress +
            NodeShift + FIELD_OFFSET(QKT_INTERNAL_HOTKEY, VirtualKey);
    }
    return NT_SUCCESS(QktCopyVirtual(
        virtualKeyAddress,
        VirtualKey,
        sizeof(*VirtualKey)));
}

static BOOLEAN QktValidateStructuralTable(
    _In_reads_(QKT_PLACEHOLDER_MAX_VK) PVOID* Table,
    _In_ ULONG NodeShift)
{
    static const ULONG samples[] = { 5, 10, 15, 20, 25, 30, 35, 40, 45 };
    for (ULONG index = 0; index < RTL_NUMBER_OF(samples); index++)
    {
        ULONG slot = samples[index];
        ULONG virtualKey = 0;
        if (!QktReadRawVirtualKey(Table[slot], NodeShift, &virtualKey) ||
            (virtualKey & 0x7F) != slot)
        {
            return FALSE;
        }
    }

    return TRUE;
}

static ULONG QktCountPlaceholderHeads(
    _In_reads_(QKT_PLACEHOLDER_MAX_VK) PVOID* Table,
    _In_ const QKT_HOTKEY_REQUEST* Request,
    _In_ ULONG NodeShift)
{
    ULONG matches = 0;
    for (ULONG slot = 0; slot < QKT_PLACEHOLDER_MAX_VK; slot++)
    {
        if (!QktIsRegisteredSlot(Request, slot))
        {
            continue;
        }

        QKT_INTERNAL_HOTKEY node;
        ULONG virtualKey = QktVirtualKeyFromSlot(slot);
        if (QktReadHotkeyNode(Table[slot], NodeShift, &node) &&
            (node.VirtualKey & 0x7F) == slot &&
            node.Identifier == Request->PlaceholderIdentifierBase + virtualKey)
        {
            matches++;
        }
    }

    return matches;
}

static NTSTATUS QktLocateSessionStateHotkeyTable(
    _In_ const QKT_HOTKEY_REQUEST* Request,
    _Outptr_result_buffer_(QKT_PLACEHOLDER_MAX_VK) PVOID** Table,
    _Out_ PULONG NodeShift,
    _Inout_ PULONG DiagnosticFlags)
{
    PVOID win32kFullBase = NULL;
    ULONG win32kFullSize = 0;
    NTSTATUS status = QktFindSystemModule(
        "win32kfull.sys",
        &win32kFullBase,
        &win32kFullSize);
    if (!NT_SUCCESS(status))
    {
        return status;
    }
    *DiagnosticFlags |= QKT_RESPONSE_FLAG_MODULE_FOUND;

    PVOID sessionModuleBase = NULL;
    ULONG sessionModuleSize = 0;
    status = QktFindSystemModule(
        "win32ksgd.sys",
        &sessionModuleBase,
        &sessionModuleSize);
    if (!NT_SUCCESS(status))
    {
        return status;
    }

    PVOID sessionRoutine = RtlFindExportedRoutineByName(
        sessionModuleBase,
        "SGDGetUserSessionState");
    if (sessionRoutine == NULL ||
        (ULONG_PTR)sessionModuleBase > MAXULONG_PTR - sessionModuleSize ||
        (ULONG_PTR)sessionRoutine < (ULONG_PTR)sessionModuleBase ||
        (ULONG_PTR)sessionRoutine >= (ULONG_PTR)sessionModuleBase + sessionModuleSize)
    {
        return STATUS_PROCEDURE_NOT_FOUND;
    }
    *DiagnosticFlags |= QKT_RESPONSE_FLAG_SESSION_EXPORT_FOUND;

    ULONG hotkeyOffset = 0;
    status = QktFindSessionHotkeyOffset(
        win32kFullBase,
        win32kFullSize,
        &hotkeyOffset);
    if (!NT_SUCCESS(status))
    {
        return status;
    }
    *DiagnosticFlags |= QKT_RESPONSE_FLAG_HK_PATTERN_FOUND;

    PVOID sessionState = NULL;
    __try
    {
        sessionState = ((QKT_GET_USER_SESSION_STATE)sessionRoutine)();
    }
    __except (EXCEPTION_EXECUTE_HANDLER)
    {
        return GetExceptionCode();
    }

    if (!QktIsKernelPointer(sessionState) ||
        (ULONG_PTR)sessionState > MAXULONG_PTR - hotkeyOffset)
    {
        return STATUS_INVALID_ADDRESS;
    }

    SIZE_T tableSize = QKT_PLACEHOLDER_MAX_VK * sizeof(PVOID);
    PVOID* result = (PVOID*)ExAllocatePoolWithTag(
        NonPagedPoolNx,
        tableSize,
        QKT_POOL_TAG);
    if (result == NULL)
    {
        return STATUS_INSUFFICIENT_RESOURCES;
    }

    status = QktCopyVirtual(
        (PUCHAR)sessionState + hotkeyOffset,
        result,
        tableSize);
    if (!NT_SUCCESS(status))
    {
        ExFreePoolWithTag(result, QKT_POOL_TAG);
        return status;
    }
    *DiagnosticFlags |= QKT_RESPONSE_FLAG_SESSION_TABLE_CANDIDATE;

    if (!QktValidateTable(result, Request, QKT_NODE_LAYOUT_WIN11))
    {
        ExFreePoolWithTag(result, QKT_POOL_TAG);
        return STATUS_NOT_FOUND;
    }

    *Table = result;
    *NodeShift = QKT_NODE_LAYOUT_WIN11;
    return STATUS_SUCCESS;
}

static NTSTATUS QktLocateHotkeyTable(
    _In_ const QKT_HOTKEY_REQUEST* Request,
    _Outptr_result_buffer_(QKT_PLACEHOLDER_MAX_VK) PVOID** Table,
    _Out_ PULONG NodeShift,
    _Inout_ PULONG DiagnosticFlags)
{
    NTSTATUS sessionStatus = QktLocateSessionStateHotkeyTable(
        Request,
        Table,
        NodeShift,
        DiagnosticFlags);
    if (NT_SUCCESS(sessionStatus))
    {
        return STATUS_SUCCESS;
    }

    *NodeShift = 0;
    PVOID imageBase = NULL;
    ULONG imageSize = 0;
    NTSTATUS status = QktFindWin32kModule(&imageBase, &imageSize);
    if (!NT_SUCCESS(status))
    {
        return status;
    }
    *DiagnosticFlags |= QKT_RESPONSE_FLAG_MODULE_FOUND;

    PVOID dataBase = NULL;
    ULONG dataSize = 0;
    status = QktFindDataSection(imageBase, imageSize, &dataBase, &dataSize);
    if (!NT_SUCCESS(status))
    {
        return status;
    }
    *DiagnosticFlags |= QKT_RESPONSE_FLAG_SECTION_FOUND;

    PUCHAR snapshot = (PUCHAR)ExAllocatePoolWithTag(NonPagedPoolNx, dataSize, QKT_POOL_TAG);
    if (snapshot == NULL)
    {
        return STATUS_INSUFFICIENT_RESOURCES;
    }

    status = QktCopyVirtual(dataBase, snapshot, dataSize);
    if (!NT_SUCCESS(status))
    {
        ExFreePoolWithTag(snapshot, QKT_POOL_TAG);
        return status;
    }

    ULONG pointerCount = dataSize / sizeof(PVOID);
    PVOID* pointers = (PVOID*)snapshot;
    for (ULONG start = 0; start + QKT_PLACEHOLDER_MAX_VK <= pointerCount; start++)
    {
        BOOLEAN registeredPointersValid = TRUE;
        for (ULONG slot = 0; slot < QKT_PLACEHOLDER_MAX_VK; slot++)
        {
            if (QktIsRegisteredSlot(Request, slot) &&
                !QktIsKernelPointer(pointers[start + slot]))
            {
                registeredPointersValid = FALSE;
                break;
            }
        }

        if (registeredPointersValid)
        {
            for (ULONG shift = 0; shift <= 224; shift += sizeof(ULONG))
            {
                BOOLEAN exactMatch = shift == 0 &&
                    QktValidateTable(&pointers[start], Request, shift);
                if (!exactMatch &&
                    !QktValidateStructuralTable(&pointers[start], shift))
                {
                    continue;
                }

                *DiagnosticFlags |= QKT_RESPONSE_FLAG_POINTER_TABLE_FOUND;
                if (shift != 0)
                {
                    *DiagnosticFlags |= QKT_RESPONSE_FLAG_DYNAMIC_VK_FOUND;
                    *DiagnosticFlags &= 0x00FFFFFFUL;
                    *DiagnosticFlags |= shift << QKT_RESPONSE_NODE_SHIFT_BITS;
                }

                SIZE_T tableSize = QKT_PLACEHOLDER_MAX_VK * sizeof(PVOID);
                PVOID* result = (PVOID*)ExAllocatePoolWithTag(
                    NonPagedPoolNx,
                    tableSize,
                    QKT_POOL_TAG);
                if (result == NULL)
                {
                    ExFreePoolWithTag(snapshot, QKT_POOL_TAG);
                    return STATUS_INSUFFICIENT_RESOURCES;
                }

                RtlCopyMemory(result, &pointers[start], tableSize);
                *Table = result;
                *NodeShift = shift;
                ExFreePoolWithTag(snapshot, QKT_POOL_TAG);
                return STATUS_SUCCESS;
            }
        }

        BOOLEAN allKernelPointers = TRUE;
        for (ULONG slot = 0; slot < QKT_PLACEHOLDER_MAX_VK; slot++)
        {
            if (!QktIsKernelPointer(pointers[start + slot]))
            {
                allKernelPointers = FALSE;
                break;
            }
        }

        if (!allKernelPointers)
        {
            continue;
        }

        *DiagnosticFlags |= QKT_RESPONSE_FLAG_POINTER_TABLE_FOUND;
        for (ULONG shift = 0; shift <= 224; shift += sizeof(ULONG))
        {
            if (!QktValidateStructuralTable(&pointers[start], shift))
            {
                continue;
            }

            if (shift != 0)
            {
                *DiagnosticFlags |= QKT_RESPONSE_FLAG_DYNAMIC_VK_FOUND;
                *DiagnosticFlags &= 0x00FFFFFFUL;
                *DiagnosticFlags |= shift << QKT_RESPONSE_NODE_SHIFT_BITS;
            }

            if (shift != 0 &&
                QktCountPlaceholderHeads(&pointers[start], Request, shift) < QKT_MIN_PLACEHOLDERS)
            {
                continue;
            }

            SIZE_T tableSize = QKT_PLACEHOLDER_MAX_VK * sizeof(PVOID);
            PVOID* result = (PVOID*)ExAllocatePoolWithTag(NonPagedPoolNx, tableSize, QKT_POOL_TAG);
            if (result == NULL)
            {
                ExFreePoolWithTag(snapshot, QKT_POOL_TAG);
                return STATUS_INSUFFICIENT_RESOURCES;
            }

            RtlCopyMemory(result, &pointers[start], tableSize);
            *Table = result;
            *NodeShift = shift;
            ExFreePoolWithTag(snapshot, QKT_POOL_TAG);
            return STATUS_SUCCESS;
        }
    }

    ExFreePoolWithTag(snapshot, QKT_POOL_TAG);
    return STATUS_NOT_FOUND;
}

static BOOLEAN QktOpenArkCheckHotkey(
    _In_ PVOID Address,
    _In_ ULONG Slot)
{
    QKT_INTERNAL_HOTKEY node;
    return QktOpenArkReadHotkeyNode(Address, &node) &&
        (node.VirtualKey & 0x7F) == Slot;
}

static NTSTATUS QktLocateOpenArkTable(
    _Outptr_result_buffer_(QKT_PLACEHOLDER_MAX_VK) PVOID** Table,
    _Inout_ PULONG DiagnosticFlags)
{
    // 严格沿用 OpenArk 的连续 128 指针与 9 个固定 VK 样本判据。
    PVOID imageBase = NULL;
    ULONG imageSize = 0;
    NTSTATUS status = QktFindWin32kModule(&imageBase, &imageSize);
    if (!NT_SUCCESS(status))
    {
        return status;
    }
    *DiagnosticFlags |= QKT_RESPONSE_FLAG_MODULE_FOUND;

    PVOID dataBase = NULL;
    ULONG dataSize = 0;
    status = QktFindDataSection(imageBase, imageSize, &dataBase, &dataSize);
    if (!NT_SUCCESS(status))
    {
        return status;
    }
    *DiagnosticFlags |= QKT_RESPONSE_FLAG_SECTION_FOUND;

    static const ULONG samples[] = { 5, 10, 15, 20, 25, 30, 35, 40, 45 };
    PVOID* pointers = (PVOID*)dataBase;
    LONG pointerCount = (LONG)(dataSize / sizeof(PVOID));
    for (LONG index = 0, runLength = 0; index < pointerCount; index++)
    {
        if (runLength == QKT_PLACEHOLDER_MAX_VK)
        {
            LONG start = index - runLength;
            *DiagnosticFlags |= QKT_RESPONSE_FLAG_POINTER_TABLE_FOUND;
            BOOLEAN valid = TRUE;
            for (ULONG sample = 0; sample < RTL_NUMBER_OF(samples); sample++)
            {
                ULONG slot = samples[sample];
                PVOID nodeAddress = NULL;
                if (!QktOpenArkReadPointer(&pointers[start + slot], &nodeAddress) ||
                    !QktOpenArkCheckHotkey(nodeAddress, slot))
                {
                    valid = FALSE;
                    break;
                }
            }

            if (valid)
            {
                SIZE_T tableSize = QKT_PLACEHOLDER_MAX_VK * sizeof(PVOID);
                PVOID* result = (PVOID*)ExAllocatePoolWithTag(
                    NonPagedPoolNx,
                    tableSize,
                    QKT_POOL_TAG);
                if (result == NULL)
                {
                    return STATUS_INSUFFICIENT_RESOURCES;
                }

                for (ULONG slot = 0; slot < QKT_PLACEHOLDER_MAX_VK; slot++)
                {
                    if (!QktOpenArkReadPointer(&pointers[start + slot], &result[slot]))
                    {
                        ExFreePoolWithTag(result, QKT_POOL_TAG);
                        return STATUS_PARTIAL_COPY;
                    }
                }

                *Table = result;
                return STATUS_SUCCESS;
            }

            index -= runLength;
            runLength = 0;
            continue;
        }

        PVOID value = NULL;
        if (QktOpenArkReadPointer(&pointers[index], &value) &&
            (ULONG_PTR)value > (ULONG_PTR)MmSystemRangeStart)
        {
            runLength++;
        }
        else
        {
            runLength = 0;
        }
    }

    return STATUS_NOT_FOUND;
}

static VOID QktCaptureOwner(
    _In_ const QKT_INTERNAL_HOTKEY* Node,
    _Out_ PQKT_HOTKEY_ITEM Item)
{
    if (Node->ThreadInfo != NULL && QktIsKernelPointer(Node->ThreadInfo))
    {
        QKT_INTERNAL_THREAD_INFO threadInfo;
        if (NT_SUCCESS(QktCopyVirtual(Node->ThreadInfo, &threadInfo, sizeof(threadInfo))) &&
            threadInfo.Thread != NULL &&
            NT_SUCCESS(ObReferenceObjectByPointer(
                threadInfo.Thread,
                0,
                *PsThreadType,
                KernelMode)))
        {
            PEPROCESS process = IoThreadToProcess(threadInfo.Thread);
            Item->ProcessId = HandleToULong(PsGetProcessId(process));
            Item->ThreadId = HandleToULong(PsGetThreadId(threadInfo.Thread));
            PCHAR processName = PsGetProcessImageFileName(process);
            if (processName != NULL)
            {
                SIZE_T nameLength = strnlen(processName, 15);
                RtlCopyMemory(Item->ProcessName, processName, nameLength);
                Item->ProcessName[nameLength] = 0;
            }

            ObDereferenceObject(threadInfo.Thread);
        }
    }

    if (Node->WindowInfo != NULL && QktIsKernelPointer(Node->WindowInfo))
    {
        QKT_INTERNAL_WINDOW_INFO windowInfo;
        if (NT_SUCCESS(QktCopyVirtual(Node->WindowInfo, &windowInfo, sizeof(windowInfo))))
        {
            Item->WindowHandle = (ULONGLONG)windowInfo.WindowHandle;
        }
    }
}

static VOID QktAppendChain(
    _In_opt_ PVOID FirstNode,
    _In_ ULONG NodeShift,
    _In_ BOOLEAN OpenArkCompatible,
    _In_ ULONG PlaceholderIdentifierBase,
    _Inout_ PQKT_HOTKEY_RESPONSE_HEADER Header,
    _Out_writes_(Capacity) PQKT_HOTKEY_ITEM Items,
    _In_ ULONG Capacity)
{
    PVOID current = FirstNode;
    ULONG visited = 0;
    while (current != NULL && visited < 4096)
    {
        QKT_INTERNAL_HOTKEY node;
        BOOLEAN read = NodeShift == QKT_NODE_LAYOUT_WIN11
            ? QktReadHotkeyNode(current, NodeShift, &node)
            : (OpenArkCompatible
                ? QktOpenArkReadHotkeyNode(current, &node)
                : QktReadHotkeyNode(current, NodeShift, &node));
        if (!read)
        {
            return;
        }

        visited++;
        BOOLEAN placeholder = node.Identifier >= PlaceholderIdentifierBase &&
            node.Identifier <= PlaceholderIdentifierBase + QKT_PLACEHOLDER_MAX_VK;
        if (!placeholder)
        {
            if (Header->Count >= Capacity || Header->Count >= QKT_MAX_HOTKEYS)
            {
                Header->Flags |= QKT_RESPONSE_FLAG_TRUNCATED;
                return;
            }

            PQKT_HOTKEY_ITEM item = &Items[Header->Count++];
            RtlZeroMemory(item, sizeof(*item));
            item->Modifiers = node.Modifiers;
            item->AdditionalModifiers = node.AdditionalModifiers;
            item->VirtualKey = node.VirtualKey;
            item->Identifier = node.Identifier;
            QktCaptureOwner(&node, item);
        }

        current = node.Next;
    }

    if (visited >= 4096)
    {
        Header->Flags |= QKT_RESPONSE_FLAG_TRUNCATED;
    }
}

_IRQL_requires_max_(PASSIVE_LEVEL)
NTSTATUS QktEnumerateHotkeys(
    PVOID SystemBuffer,
    ULONG InputLength,
    ULONG OutputLength,
    BOOLEAN OpenArkCompatible,
    PULONG_PTR Information)
{
    if (SystemBuffer == NULL ||
        InputLength < sizeof(QKT_HOTKEY_REQUEST) ||
        OutputLength < sizeof(QKT_HOTKEY_RESPONSE_HEADER))
    {
        *Information = sizeof(QKT_HOTKEY_RESPONSE_HEADER);
        return STATUS_BUFFER_TOO_SMALL;
    }

    QKT_HOTKEY_REQUEST request;
    RtlCopyMemory(&request, SystemBuffer, sizeof(request));
    ULONG expectedIdentifierBase = OpenArkCompatible
        ? QKT_OPENARK_PLACEHOLDER_ID_BASE
        : QKT_PLACEHOLDER_ID_BASE;
    if (request.Magic != QKT_PROTOCOL_MAGIC ||
        request.Version != QKT_PROTOCOL_VERSION ||
        request.RequestSize != sizeof(request) ||
        request.PlaceholderIdentifierBase != expectedIdentifierBase ||
        request.PlaceholderModifiers != QKT_MOD_ALT ||
        request.PlaceholderAdditionalModifiers != QKT_MOD_NOREPEAT ||
        QktCountRegisteredSlots(&request) < QKT_MIN_PLACEHOLDERS)
    {
        *Information = 0;
        return STATUS_INVALID_PARAMETER;
    }

    RtlZeroMemory(SystemBuffer, OutputLength);
    PQKT_HOTKEY_RESPONSE_HEADER header = (PQKT_HOTKEY_RESPONSE_HEADER)SystemBuffer;
    header->Magic = QKT_PROTOCOL_MAGIC;
    header->Version = QKT_PROTOCOL_VERSION;
    header->HeaderSize = sizeof(*header);
    header->ItemSize = sizeof(QKT_HOTKEY_ITEM);
    if (OpenArkCompatible)
    {
        header->Flags |= QKT_RESPONSE_FLAG_OPENARK_COMPATIBLE;
    }

    RTL_OSVERSIONINFOW version;
    RtlZeroMemory(&version, sizeof(version));
    version.dwOSVersionInfoSize = sizeof(version);
    if (NT_SUCCESS(RtlGetVersion(&version)))
    {
        header->WindowsBuildNumber = version.dwBuildNumber;
    }

#if !defined(_WIN64)
    *Information = sizeof(*header);
    return STATUS_NOT_SUPPORTED;
#else
    PVOID* table = NULL;
    ULONG nodeShift = 0;
    NTSTATUS status;
    if (OpenArkCompatible)
    {
        status = QktLocateOpenArkTable(&table, &header->Flags);
        if (!NT_SUCCESS(status))
        {
            status = QktLocateSessionStateHotkeyTable(
                &request,
                &table,
                &nodeShift,
                &header->Flags);
        }
    }
    else
    {
        status = QktLocateHotkeyTable(
            &request,
            &table,
            &nodeShift,
            &header->Flags);
    }
    if (!NT_SUCCESS(status))
    {
        *Information = sizeof(*header);
        if (status == STATUS_NOT_FOUND)
        {
            return STATUS_SUCCESS;
        }

        return status;
    }

    header->Flags |= QKT_RESPONSE_FLAG_TABLE_FOUND;
    ULONG capacity = (OutputLength - sizeof(*header)) / sizeof(QKT_HOTKEY_ITEM);
    PQKT_HOTKEY_ITEM items = (PQKT_HOTKEY_ITEM)((PUCHAR)SystemBuffer + sizeof(*header));
    for (ULONG virtualKey = 0; virtualKey < QKT_PLACEHOLDER_MAX_VK; virtualKey++)
    {
        QktAppendChain(
            table[virtualKey],
            nodeShift,
            OpenArkCompatible,
            expectedIdentifierBase,
            header,
            items,
            capacity);
    }

    ExFreePoolWithTag(table, QKT_POOL_TAG);
    *Information = sizeof(*header) + (header->Count * sizeof(QKT_HOTKEY_ITEM));
    return STATUS_SUCCESS;
#endif
}

static NTSTATUS QktCompleteIrp(
    _Inout_ PIRP Irp,
    _In_ NTSTATUS Status,
    _In_ ULONG_PTR Information)
{
    Irp->IoStatus.Status = Status;
    Irp->IoStatus.Information = Information;
    IoCompleteRequest(Irp, IO_NO_INCREMENT);
    return Status;
}

static NTSTATUS QktCreateClose(
    _In_ PDEVICE_OBJECT DeviceObject,
    _Inout_ PIRP Irp)
{
    UNREFERENCED_PARAMETER(DeviceObject);
    return QktCompleteIrp(Irp, STATUS_SUCCESS, 0);
}

static NTSTATUS QktDeviceControl(
    _In_ PDEVICE_OBJECT DeviceObject,
    _Inout_ PIRP Irp)
{
    UNREFERENCED_PARAMETER(DeviceObject);
    PIO_STACK_LOCATION stack = IoGetCurrentIrpStackLocation(Irp);
    ULONG_PTR information = 0;
    NTSTATUS status;

    ULONG ioControlCode = stack->Parameters.DeviceIoControl.IoControlCode;
    if (ioControlCode != IOCTL_QKT_ENUM_HOTKEYS &&
        ioControlCode != IOCTL_QKT_ENUM_HOTKEYS_OPENARK)
    {
        status = STATUS_INVALID_DEVICE_REQUEST;
    }
    else
    {
        status = QktEnumerateHotkeys(
            Irp->AssociatedIrp.SystemBuffer,
            stack->Parameters.DeviceIoControl.InputBufferLength,
            stack->Parameters.DeviceIoControl.OutputBufferLength,
            ioControlCode == IOCTL_QKT_ENUM_HOTKEYS_OPENARK,
            &information);
    }

    return QktCompleteIrp(Irp, status, information);
}

static VOID QktUnload(_In_ PDRIVER_OBJECT DriverObject)
{
    IoDeleteSymbolicLink(&QktSymbolicLink);
    if (DriverObject->DeviceObject != NULL)
    {
        IoDeleteDevice(DriverObject->DeviceObject);
    }
}

NTSTATUS DriverEntry(
    _In_ PDRIVER_OBJECT DriverObject,
    _In_ PUNICODE_STRING RegistryPath)
{
    UNREFERENCED_PARAMETER(RegistryPath);
    UNICODE_STRING deviceName;
    RtlInitUnicodeString(&deviceName, QKT_DEVICE_NAME);
    RtlInitUnicodeString(&QktSymbolicLink, QKT_SYMBOLIC_LINK_NAME);

    NTSTATUS status = IoCreateDeviceSecure(
        DriverObject,
        0,
        &deviceName,
        QKT_DEVICE_TYPE,
        FILE_DEVICE_SECURE_OPEN,
        FALSE,
        &SDDL_DEVOBJ_SYS_ALL_ADM_ALL,
        &GUID_DEVCLASS_QUICK_KEY_TIPS,
        &QktDeviceObject);
    if (!NT_SUCCESS(status))
    {
        return status;
    }

    QktDeviceObject->Flags |= DO_BUFFERED_IO;
    DriverObject->MajorFunction[IRP_MJ_CREATE] = QktCreateClose;
    DriverObject->MajorFunction[IRP_MJ_CLOSE] = QktCreateClose;
    DriverObject->MajorFunction[IRP_MJ_DEVICE_CONTROL] = QktDeviceControl;
    DriverObject->DriverUnload = QktUnload;

    status = IoCreateSymbolicLink(&QktSymbolicLink, &deviceName);
    if (!NT_SUCCESS(status))
    {
        IoDeleteDevice(QktDeviceObject);
        QktDeviceObject = NULL;
        return status;
    }

    QktDeviceObject->Flags &= ~DO_DEVICE_INITIALIZING;
    return STATUS_SUCCESS;
}
