#pragma once

#include "CanFrame.h"

namespace CanProtocol
{
constexpr uint32_t ID_PA_EVENT_BASE = 0x180;
constexpr uint32_t ID_SET_PS_BASE = 0x200;
constexpr uint32_t ID_CFG_BASE = 0x280;
constexpr uint32_t ID_HEARTBEAT_BASE = 0x300;
constexpr uint32_t ID_ERROR_BASE = 0x380;
constexpr uint32_t ID_BOOT_BASE = 0x700;

inline CanFrame makeHeartbeat(uint8_t nodeId, uint8_t major, uint8_t minor, uint8_t statusFlags, uint8_t canState, uint16_t uptimeS, uint8_t resetReason)
{
    CanFrame f{}; f.id = ID_HEARTBEAT_BASE + nodeId; f.dlc = 8;
    f.data = {major, minor, statusFlags, canState, static_cast<uint8_t>(uptimeS & 0xFF), static_cast<uint8_t>(uptimeS >> 8), resetReason, 0};
    return f;
}
inline CanFrame makeBoot(uint8_t nodeId, uint8_t major, uint8_t minor, uint8_t patch, uint8_t resetReason, uint8_t hwRev)
{
    CanFrame f{}; f.id = ID_BOOT_BASE + nodeId; f.dlc = 8;
    f.data = {major, minor, patch, nodeId, resetReason, hwRev, 0, 0}; return f;
}
inline CanFrame makePaEvent(uint8_t nodeId, uint8_t paBitmap, uint8_t changedMask, uint8_t psBitmap, uint8_t statusFlags)
{
    CanFrame f{}; f.id = ID_PA_EVENT_BASE + nodeId; f.dlc = 8;
    f.data = {paBitmap, changedMask, psBitmap, statusFlags, 0, 0, 0, 0}; return f;
}
inline bool decodeSetPs(const CanFrame &frame, uint8_t nodeId, uint8_t &mask, uint8_t &values)
{
    if (frame.id != (ID_SET_PS_BASE + nodeId) || frame.dlc < 2) return false;
    mask = frame.data[0]; values = frame.data[1]; return true;
}
}
